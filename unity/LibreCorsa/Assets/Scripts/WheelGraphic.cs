using UnityEngine;
using UnityEngine.UI;

namespace LibreCorsa
{
    internal sealed class WheelGraphic : MaskableGraphic
    {
        private static readonly Color32 RimOuterEdge = new(195, 212, 226, 170);
        private static readonly Color32 RimBody = new(24, 30, 38, 232);
        private static readonly Color32 RimInnerBevel = new(74, 88, 102, 200);
        private static readonly Color32 GripPad = new(40, 48, 58, 240);
        private static readonly Color32 SpokeMetal = new(62, 74, 88, 238);
        private static readonly Color32 SpokeHighlight = new(126, 146, 166, 210);
        private static readonly Color32 HubBezel = new(165, 184, 202, 230);
        private static readonly Color32 HubCenter = new(18, 24, 31, 242);
        private static readonly Color32 CenterMarker = new(100, 227, 172, 255);
        private static readonly Color32 AccentRed = new(235, 86, 78, 245);
        private static readonly Color32 AccentAmber = new(242, 186, 68, 245);
        private static readonly Color32 AccentBlue = new(86, 174, 245, 245);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float r = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.47f;
            float rimThickness = r * 0.19f;
            float innerR = r - rimThickness;
            float hubR = r * 0.25f;

            // Spokes behind rim & hub
            AddTaperedSpoke(mesh, new Vector2(-1f, -0.08f).normalized, hubR * 0.72f, innerR + 3f, r * 0.145f, r * 0.085f, SpokeMetal);
            AddTaperedSpoke(mesh, new Vector2(1f, -0.08f).normalized, hubR * 0.72f, innerR + 3f, r * 0.145f, r * 0.085f, SpokeMetal);
            AddTaperedSpoke(mesh, Vector2.down, hubR * 0.72f, innerR + 3f, r * 0.155f, r * 0.095f, SpokeMetal);

            // Subtle metallic trim ribs on the spokes
            AddTaperedSpoke(mesh, new Vector2(-1f, -0.08f).normalized, hubR * 0.92f, innerR - 2f, r * 0.032f, r * 0.022f, SpokeHighlight);
            AddTaperedSpoke(mesh, new Vector2(1f, -0.08f).normalized, hubR * 0.92f, innerR - 2f, r * 0.032f, r * 0.022f, SpokeHighlight);
            AddTaperedSpoke(mesh, Vector2.down, hubR * 0.92f, innerR - 2f, r * 0.032f, r * 0.022f, SpokeHighlight);

            // Rim outer highlight, main dark alcantara body, and inner bevel
            AddRing(mesh, innerR, r, 64, RimBody);
            AddRing(mesh, r - 2.2f, r, 64, RimOuterEdge);
            AddRing(mesh, innerR, innerR + 2.2f, 64, RimInnerBevel);

            // Sculpted 9-o'clock and 3-o'clock grip bolsters
            AddArc(mesh, innerR - r * 0.015f, r + r * 0.012f, 152f, 208f, 14, GripPad);
            AddArc(mesh, innerR - r * 0.015f, r + r * 0.012f, -28f, 28f, 14, GripPad);

            // Bold 12-o'clock top-center racing stripe
            AddArc(mesh, innerR - 0.5f, r + 0.5f, 84.5f, 95.5f, 6, CenterMarker);

            // Center hub boss
            AddDisc(mesh, Vector2.zero, hubR, 32, HubBezel);
            AddDisc(mesh, Vector2.zero, hubR * 0.84f, 32, HubCenter);
            AddRing(mesh, hubR * 0.42f, hubR * 0.52f, 24, CenterMarker);

            // Motorsport spoke buttons (left & right clusters)
            float btnR = r * 0.032f;
            AddDisc(mesh, new Vector2(-r * 0.46f, r * 0.01f), btnR, 12, AccentRed);
            AddDisc(mesh, new Vector2(-r * 0.57f, -r * 0.06f), btnR, 12, AccentAmber);
            AddDisc(mesh, new Vector2(r * 0.46f, r * 0.01f), btnR, 12, CenterMarker);
            AddDisc(mesh, new Vector2(r * 0.57f, -r * 0.06f), btnR, 12, AccentBlue);
        }

        private static void AddRing(VertexHelper mesh, float innerRadius, float outerRadius, int segments, Color32 tint)
        {
            AddArc(mesh, innerRadius, outerRadius, 0f, 360f, segments, tint);
        }

        private static void AddArc(VertexHelper mesh, float innerRadius, float outerRadius, float startDeg, float endDeg, int segments, Color32 tint)
        {
            int baseIndex = mesh.currentVertCount;
            float startRad = startDeg * Mathf.Deg2Rad;
            float stepRad = (endDeg - startDeg) * Mathf.Deg2Rad / segments;
            for (int i = 0; i <= segments; i++)
            {
                float a = startRad + i * stepRad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                mesh.AddVert(dir * innerRadius, tint, Vector2.zero);
                mesh.AddVert(dir * outerRadius, tint, Vector2.zero);
                if (i == segments)
                    continue;
                int v = baseIndex + i * 2;
                mesh.AddTriangle(v, v + 1, v + 3);
                mesh.AddTriangle(v, v + 3, v + 2);
            }
        }

        private static void AddDisc(VertexHelper mesh, Vector2 center, float radius, int segments, Color32 tint)
        {
            int centerIndex = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float a = i * 2f * Mathf.PI / segments;
                mesh.AddVert(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, tint, Vector2.zero);
                if (i > 0)
                    mesh.AddTriangle(centerIndex, centerIndex + i, centerIndex + i + 1);
            }
        }

        private static void AddTaperedSpoke(VertexHelper mesh, Vector2 dir, float startDist, float endDist, float startHalfWidth, float endHalfWidth, Color32 tint)
        {
            var perp = new Vector2(-dir.y, dir.x);
            Vector2 s = dir * startDist;
            Vector2 e = dir * endDist;
            AddQuad(mesh, s - perp * startHalfWidth, e - perp * endHalfWidth, e + perp * endHalfWidth, s + perp * startHalfWidth, tint);
        }

        private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
