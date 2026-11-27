#include "sim/SimWorld.h"

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <memory>

namespace {

struct WheelFrame {
    float steerRad;
    float spinRad;
};

struct DrivingFrame {
    float x, y, z;
    float qx, qy, qz, qw;
    float speedKmh;
    float throttle;
    float brake;
    int32_t gear;
    int32_t groundedMask;
    WheelFrame wheels[4];
    float rpm;
    float redlineRpm;
    float tireScrub;
    float kerbIntensity;
};

static_assert(sizeof(DrivingFrame) == 96);

struct UnitySession {
    lc::SimWorld world;
    bool reverseMode = false;
    float shiftCooldown = 0.0f;
};

void reset(UnitySession& session) {
    session.reverseMode = false;
    session.shiftCooldown = 0.0f;
    session.world.resetSession("amg_gt3", 0);
    session.world.setAssists(true, 3, true, true);
}

float finiteClamp(float value, float lower, float upper) {
    return std::isfinite(value) ? std::clamp(value, lower, upper) : 0.0f;
}

} // namespace

#define LC_UNITY_EXPORT extern "C" __attribute__((visibility("default")))

LC_UNITY_EXPORT UnitySession* lc_unity_create(
    const uint8_t* track, int32_t trackBytes,
    const uint8_t* road, int32_t roadBytes,
    const uint8_t* walls, int32_t wallBytes
) {
    if (!track || trackBytes <= 0 || !road || roadBytes <= 0 || !walls || wallBytes <= 0) {
        return nullptr;
    }
    try {
        auto session = std::make_unique<UnitySession>();
        if (!session->world.loadTrack("rwanda_official_short", track, trackBytes, road, roadBytes, walls, wallBytes)) {
            return nullptr;
        }
        reset(*session);
        return session.release();
    } catch (...) {
        return nullptr;
    }
}

LC_UNITY_EXPORT void lc_unity_destroy(UnitySession* session) {
    delete session;
}

LC_UNITY_EXPORT void lc_unity_reset(UnitySession* session) {
    reset(*session);
}

LC_UNITY_EXPORT void lc_unity_step(
    UnitySession* session, float seconds, float throttle, float brake, float steer, int32_t direct, int32_t reverse
) {
    const float dt = finiteClamp(seconds, 0.0f, 0.1f);
    const auto& prevTel = session->world.playerTelemetry();
    const bool wantReverse = reverse != 0;
    if (wantReverse != session->reverseMode) {
        if (!wantReverse || std::abs(prevTel.speedKmh) < 15.0) {
            session->reverseMode = wantReverse;
            session->shiftCooldown = 0.0f;
            session->world.setAssists(true, 3, !wantReverse, true);
        }
    }

    if (session->shiftCooldown > 0.0f) {
        session->shiftCooldown = std::max(0.0f, session->shiftCooldown - dt);
    }

    lc::PlayerControlInput input;
    input.throttle = finiteClamp(throttle, 0.0f, 1.0f);
    input.brake = finiteClamp(brake, 0.0f, 1.0f);
    input.steer = finiteClamp(steer, -1.0f, 1.0f);
    input.steeringMode = direct ? lc::SteeringMode::DirectSteer : lc::SteeringMode::AssistSteer;

    if (session->reverseMode && prevTel.gear > -1) {
        session->world.setAssists(true, 3, false, true);
        if (session->shiftCooldown <= 0.0f) {
            input.downshift = true;
            session->shiftCooldown = 0.22f;
        }
        input.throttle = 0.0f;
    } else if (!session->reverseMode && prevTel.gear < 1) {
        session->world.setAssists(true, 3, false, true);
        if (session->shiftCooldown <= 0.0f) {
            input.upshift = true;
            session->shiftCooldown = 0.22f;
        }
        input.throttle = 0.0f;
    } else if (!session->reverseMode && prevTel.gear >= 1) {
        session->world.setAssists(true, 3, true, true);
    }

    session->world.step(dt, input);
}

LC_UNITY_EXPORT void lc_unity_read(const UnitySession* session, DrivingFrame* out) {
    const auto& tel = session->world.playerTelemetry();
    out->x = static_cast<float>(tel.position.x);
    out->y = static_cast<float>(tel.position.y);
    out->z = static_cast<float>(tel.position.z);
    out->qx = static_cast<float>(tel.quaternion.x);
    out->qy = static_cast<float>(tel.quaternion.y);
    out->qz = static_cast<float>(tel.quaternion.z);
    out->qw = static_cast<float>(tel.quaternion.w);
    out->speedKmh = static_cast<float>(tel.speedKmh);
    out->throttle = static_cast<float>(tel.throttleApplied);
    out->brake = static_cast<float>(tel.brakeApplied);
    out->gear = tel.gear;
    out->groundedMask = 0;
    double scrub = 0.0;
    double kerb = 0.0;
    const double absSpeedMs = std::abs(tel.speedMs);
    const double speedFactor = std::clamp((absSpeedMs - 4.0) / 10.0, 0.0, 1.0);
    for (int i = 0; i < 4; i++) {
        const auto& wheel = tel.wheels[i];
        out->wheels[i] = {static_cast<float>(wheel.steerRad), static_cast<float>(wheel.rotationRad)};
        if (wheel.grounded) {
            out->groundedMask |= 1 << i;
        }
        if (wheel.fzN >= 100.0) {
            const double longitudinal = (std::abs(wheel.slipRatio) - 0.16) / 0.52;
            const double lateral = (std::abs(wheel.slipAngleRad) - 0.09) / 0.28;
            scrub = std::max(scrub, std::clamp(std::max(longitudinal, lateral), 0.0, 1.0));
            if (wheel.surface == lc::TrackSurfaceKind::Kerb) {
                kerb = std::max(kerb, std::min(1.0, absSpeedMs / 35.0));
            }
        }
    }
    out->rpm = static_cast<float>(tel.rpm);
    out->redlineRpm = static_cast<float>(tel.redlineRpm);
    out->tireScrub = static_cast<float>(scrub * speedFactor);
    out->kerbIntensity = static_cast<float>(kerb);
}
