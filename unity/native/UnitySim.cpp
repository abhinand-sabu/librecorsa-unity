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
};

static_assert(sizeof(DrivingFrame) == 80);

void reset(lc::SimWorld& world) {
    world.resetSession("amg_gt3", 0);
    world.setAssists(true, 3, true, true);
}

float finiteClamp(float value, float lower, float upper) {
    return std::isfinite(value) ? std::clamp(value, lower, upper) : 0.0f;
}

} // namespace

#define LC_UNITY_EXPORT extern "C" __attribute__((visibility("default")))

LC_UNITY_EXPORT lc::SimWorld* lc_unity_create(
    const uint8_t* track, int32_t trackBytes,
    const uint8_t* road, int32_t roadBytes,
    const uint8_t* walls, int32_t wallBytes
) {
    if (!track || trackBytes <= 0 || !road || roadBytes <= 0 || !walls || wallBytes <= 0) {
        return nullptr;
    }
    try {
        auto world = std::make_unique<lc::SimWorld>();
        if (!world->loadTrack("rwanda_official_short", track, trackBytes, road, roadBytes, walls, wallBytes)) {
            return nullptr;
        }
        reset(*world);
        return world.release();
    } catch (...) {
        return nullptr;
    }
}

LC_UNITY_EXPORT void lc_unity_destroy(lc::SimWorld* world) {
    delete world;
}

LC_UNITY_EXPORT void lc_unity_reset(lc::SimWorld* world) {
    reset(*world);
}

LC_UNITY_EXPORT void lc_unity_step(
    lc::SimWorld* world, float seconds, float throttle, float brake, float steer, int32_t direct
) {
    lc::PlayerControlInput input;
    input.throttle = finiteClamp(throttle, 0.0f, 1.0f);
    input.brake = finiteClamp(brake, 0.0f, 1.0f);
    input.steer = finiteClamp(steer, -1.0f, 1.0f);
    input.steeringMode = direct ? lc::SteeringMode::DirectSteer : lc::SteeringMode::AssistSteer;
    world->step(finiteClamp(seconds, 0.0f, 0.1f), input);
}

LC_UNITY_EXPORT void lc_unity_read(const lc::SimWorld* world, DrivingFrame* out) {
    const auto& tel = world->playerTelemetry();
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
    for (int i = 0; i < 4; i++) {
        const auto& wheel = tel.wheels[i];
        out->wheels[i] = {static_cast<float>(wheel.steerRad), static_cast<float>(wheel.rotationRad)};
        if (wheel.grounded) {
            out->groundedMask |= 1 << i;
        }
    }
}
