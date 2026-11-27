using UnityEngine;
using UnityEngine.UI;

namespace LibreCorsa
{
    internal sealed class WheelGraphic : MaskableGraphic
    {
        private static readonly Color32 PaddleMetal = new(138, 152, 166, 200);
        private static readonly Color32 RimOuterEdge = new(175, 194, 210, 185);
        private static readonly Color32 RimDark = new(22, 27, 34, 240);
        private static readonly Color32 RimInnerBevel = new(64, 76, 90, 215);
        private static readonly Color32 GripAlcantara = new(36, 43, 52, 248);
        private static readonly Color32 GripStitch = new(100, 227, 172, 150);
        private static readonly Color32 CarbonPlate = new(28, 34, 42, 244);
        private static readonly Color32 CarbonEdge = new(86, 102, 118, 220);
        private static readonly Color32 ScreenBg = new(10, 16, 22, 248);
        private static readonly Color32 ScreenBezel = new(115, 134, 152, 225);
        private static readonly Color32 HubBezel = new(170, 188, 204, 235);
        private static readonly Color32 HubCore = new(16, 21, 28, 248);
        private static readonly Color32 Mint = new(100, 227, 172, 255);
        private static readonly Color32 RedBtn = new(235, 78, 70, 250);
        private static readonly Color32 AmberBtn = new(244, 188, 66, 250);
        private static readonly Color32 BlueBtn = new(78, 170, 245, 250);
        private static readonly Color32 DialOuter = new(56, 66, 78, 245);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float r = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.465f;
            float rimThick = r * 0.175f;
            float innerR = r - rimThick;

            // Metallic shift paddles peeking behind the upper spokes
            AddQuad(mesh, new Vector2(-r * 0.78f, r * 0.12f), new Vector2(-r * 0.56f, r * 0.16f),
                new Vector2(-r * 0.52f, r * 0.42f), new Vector2(-r * 0.74f, r * 0.36f), PaddleMetal);
            AddQuad(mesh, new Vector2(r * 0.56f, r * 0.16f), new Vector2(r * 0.78f, r * 0.12f),
                new Vector2(r * 0.74f, r * 0.36f), new Vector2(r * 0.52f, r * 0.42f), PaddleMetal);

            // Flat-bottom GT3 racing rim (flattened cleanly at bottom y = -r * 0.74)
            AddFlatBottomRing(mesh, innerR, r, 64, RimDark);
            AddFlatBottomRing(mesh, r - 2.4f, r, 64, RimOuterEdge);
            AddFlatBottomRing(mesh, innerR, innerR + 2.2f, 64, RimInnerBevel);

            // Ergonomic 9-o'clock and 3-o'clock alcantara grips with subtle thumb bolsters
            AddArc(mesh, innerR - r * 0.03f, r + r * 0.015f, 146f, 214f, 16, GripAlcantara);
            AddArc(mesh, innerR - r * 0.03f, r + r * 0.015f, -34f, 34f, 16, GripAlcantara);
            AddArc(mesh, innerR - r * 0.01f, innerR + r * 0.02f, 154f, 206f, 12, GripStitch);
            AddArc(mesh, innerR - r * 0.01f, innerR + r * 0.02f, -26f, 26f, 12, GripStitch);

            // Bold 12-o'clock motorsport center stripe
            AddArc(mesh, innerR - 0.5f, r + 0.5f, 84f, 96f, 6, Mint);

            // Sculpted GT3 butterfly carbon center plate + lower bridge spoke
            AddQuad(mesh, new Vector2(-innerR - 3f, -r * 0.16f), new Vector2(innerR + 3f, -r * 0.16f),
                new Vector2(innerR * 0.94f, r * 0.18f), new Vector2(-innerR * 0.94f, r * 0.18f), CarbonPlate);
            AddQuad(mesh, new Vector2(-r * 0.38f, -r * 0.24f), new Vector2(r * 0.38f, -r * 0.24f),
                new Vector2(r * 0.44f, r * 0.30f), new Vector2(-r * 0.44f, r * 0.30f), CarbonPlate);
            // Lower twin-strut spoke to the flat bottom
            AddQuad(mesh, new Vector2(-r * 0.22f, -r * 0.72f), new Vector2(-r * 0.08f, -r * 0.72f),
                new Vector2(-r * 0.10f, -r * 0.14f), new Vector2(-r * 0.26f, -r * 0.14f), CarbonPlate);
            AddQuad(mesh, new Vector2(r * 0.08f, -r * 0.72f), new Vector2(r * 0.22f, -r * 0.72f),
                new Vector2(r * 0.26f, -r * 0.14f), new Vector2(r * 0.10f, -r * 0.14f), CarbonPlate);
            // Metallic outline strip across upper butterfly plate
            AddQuad(mesh, new Vector2(-innerR * 0.88f, r * 0.15f), new Vector2(innerR * 0.88f, r * 0.15f),
                new Vector2(innerR * 0.86f, r * 0.185f), new Vector2(-innerR * 0.86f, r * 0.185f), CarbonEdge);

            // Integrated top telemetry display + 5 shift LEDs
            AddQuad(mesh, new Vector2(-r * 0.25f, r * 0.11f), new Vector2(r * 0.25f, r * 0.11f),
                new Vector2(r * 0.25f, r * 0.29f), new Vector2(-r * 0.25f, r * 0.29f), ScreenBezel);
            AddQuad(mesh, new Vector2(-r * 0.22f, r * 0.135f), new Vector2(r * 0.22f, r * 0.135f),
                new Vector2(r * 0.22f, r * 0.265f), new Vector2(-r * 0.22f, r * 0.265f), ScreenBg);
            Color32[] leds = { Mint, Mint, AmberBtn, RedBtn, RedBtn };
            for (int i = 0; i < leds.Length; i++)
            {
                float lx = (-0.16f + i * 0.08f) * r;
                AddDisc(mesh, new Vector2(lx, r * 0.225f), r * 0.022f, 8, leds[i]);
            }

            // Center hub boss
            float hubR = r * 0.17f;
            AddDisc(mesh, new Vector2(0f, -r * 0.06f), hubR, 28, HubBezel);
            AddDisc(mesh, new Vector2(0f, -r * 0.06f), hubR * 0.80f, 28, HubCore);
            AddRingAt(mesh, new Vector2(0f, -r * 0.06f), hubR * 0.40f, hubR * 0.52f, 20, Mint);

            // Dual rotary encoder dials (TC / ABS)
            float dialR = r * 0.068f;
            AddDisc(mesh, new Vector2(-r * 0.30f, -r * 0.10f), dialR, 14, DialOuter);
            AddDisc(mesh, new Vector2(-r * 0.30f, -r * 0.10f), dialR * 0.55f, 12, AmberBtn);
            AddDisc(mesh, new Vector2(r * 0.30f, -r * 0.10f), dialR, 14, DialOuter);
            AddDisc(mesh, new Vector2(r * 0.30f, -r * 0.10f), dialR * 0.55f, 12, BlueBtn);

            // Motorsport button clusters on left & right spokes
            float btnR = r * 0.036f;
            AddDisc(mesh, new Vector2(-r * 0.54f, r * 0.05f), btnR, 12, RedBtn);
            AddDisc(mesh, new Vector2(-r * 0.65f, -r * 0.04f), btnR, 12, AmberBtn);
            AddDisc(mesh, new Vector2(-r * 0.49f, -r * 0.07f), btnR, 12, BlueBtn);
            AddDisc(mesh, new Vector2(r * 0.54f, r * 0.05f), btnR, 12, Mint);
            AddDisc(mesh, new Vector2(r * 0.65f, -r * 0.04f), btnR, 12, RedBtn);
            AddDisc(mesh, new Vector2(r * 0.49f, -r * 0.07f), btnR, 12, AmberBtn);
        }

        private static void AddFlatBottomRing(VertexHelper mesh, float innerRadius, float outerRadius, int segments, Color32 tint)
        {
            float flatOuterY = -outerRadius * 0.78f;
            float flatInnerY = flatOuterY + (outerRadius - innerRadius);
            int baseIndex = mesh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * 2f * Mathf.PI / segments;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 pIn = dir * innerRadius;
                Vector2 pOut = dir * outerRadius;
                if (pOut.y < flatOuterY)
                    pOut.y = flatOuterY;
                if (pIn.y < flatInnerY)
                    pIn.y = flatInnerY;
                mesh.AddVert(pIn, tint, Vector2.zero);
                mesh.AddVert(pOut, tint, Vector2.zero);
                if (i == segments)
                    continue;
                int v = baseIndex + i * 2;
                mesh.AddTriangle(v, v + 1, v + 3);
                mesh.AddTriangle(v, v + 3, v + 2);
            }
        }

        private static void AddRingAt(VertexHelper mesh, Vector2 center, float innerRadius, float outerRadius, int segments, Color32 tint)
        {
            int baseIndex = mesh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * 2f * Mathf.PI / segments;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                mesh.AddVert(center + dir * innerRadius, tint, Vector2.zero);
                mesh.AddVert(center + dir * outerRadius, tint, Vector2.zero);
                if (i == segments)
                    continue;
                int v = baseIndex + i * 2;
                mesh.AddTriangle(v, v + 1, v + 3);
                mesh.AddTriangle(v, v + 3, v + 2);
            }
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
