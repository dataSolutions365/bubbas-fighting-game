using UnityEngine;

namespace Bubba.Gorilla
{
    /// The other painted arenas as 3D scenery: Ring of Fire, Cliff, Ice Lake, Frozen Palace, Dino Valley and the Boxing Ring.
    /// Each one is Preston's Hyper3D models in front of the top of his own painting (PaintedFar), on a ground that runs out to it.
    /// A model that isn't in Resources/ArenaModels is simply left out.
    public partial class GorillaCity
    {
        private void Wild(Color fog, Layout layout)
        {
            var rng = new System.Random(7000 + (int)layout);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var black = Solid("black", Color.black);
            Pack ground = new Pack(), rock = new Pack(), far = new Pack();
            // Preston's ground photo for this arena, if it's in, carries the ground out to the painting.
            string photo = layout == Layout.Dino ? "ground-jungle-dirt" : layout == Layout.Fire ? "ground-lava-rock" : layout == Layout.Palace ? "ground-ice-floor"
                         : layout == Layout.IceLake ? "ground-lake-ice" : null;
            var own = photo != null ? Resources.Load<Texture2D>("ArenaTextures/" + photo) : null;
            if (own != null) own.wrapMode = TextureWrapMode.Repeat;
            Material groundM = CityMat(own != null ? own : Turf(), black, Color.white, Color.black);
            float tileU = own != null ? 133f : 80f; // 6 m a tile for a photo
            Material rockM = CityMat(StoneBlocks(), black, Color.white, Color.black);
            Material farM = CityMat(Turf(), black, Color.white, Color.black);

            Bounds WorldBounds(Transform t)
            {
                var rs = t.GetComponentsInChildren<Renderer>();
                var b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }

            bool Model(string name, Vector3 at, float height, float yaw = 0f) => GorillaGlb.Place(transform, name, at, height, 180f + yaw) != null;
            void Ground(Color c, float y, float z1)
            {
                ground.tint = c;
                ground.Quad(new Vector3(-400f, y, -40f), new Vector3(400f, y, -40f), new Vector3(400f, y, z1), new Vector3(-400f, y, z1), Vector3.up,
                            Vector2.zero, new Vector2(tileU, 0f), new Vector2(tileU, own != null ? (z1 + 40f) / 6f : 30f), new Vector2(0f, own != null ? (z1 + 40f) / 6f : 30f));
                ground.tint = Color.white;
            }

            Sky(fog);
            skyMat.SetFloat("_Stars", 0f);
            skyMat.SetFloat("_Moon", 0f);
            switch (layout)
            {
                case Layout.Fire:
                {
                    // Cracked black rock, lava rock spires, fern palms and the fossil, the erupting volcano painted behind.
                    Ground(new Color(0.6f, 0.54f, 0.5f), -0.04f, 160f);
                    // Sunk a little into the rock with a dark scorched patch under it, so the fossil sits in the ground.
                    // The skeleton model stands up, so lay it on its side, half sunk in the rock like a fossil.
                    var bones = GorillaGlb.Place(transform, "dino-skeleton", new Vector3(-12f, 0f, 15f), 3.2f, 280f);
                    if (bones != null)
                    {
                        var wb = WorldBounds(bones);
                        // Roll it about its length (the longer flat side of its bounds).
                        Vector3 along = wb.size.x >= wb.size.z ? Vector3.right : Vector3.forward;
                        bones.RotateAround(wb.center, along, 82f);
                        wb = WorldBounds(bones);
                        bones.position += new Vector3(-12f - wb.center.x, -0.25f - wb.min.y - wb.size.y * 0.45f, 15f - wb.center.z);
                    }
                    rock.tint = new Color(0.12f, 0.1f, 0.09f);
                    rock.Blob(new Vector3(-12f, -0.25f, 15f), new Vector3(5.5f, 0.35f, 2.6f), 3, 10, 2f);
                    rock.tint = Color.white;
                    Model("lava-rock", new Vector3(-20f, 0f, 22f), 11f, 20f);
                    Model("lava-rock", new Vector3(18f, 0f, 20f), 9f, 140f);
                    Model("lava-rock", new Vector3(34f, 0f, 38f), 15f, 70f);
                    Model("lava-rock", new Vector3(-38f, 0f, 44f), 17f, 250f);
                    Model("fern-palm", new Vector3(-27f, 0f, 12f), 9f, 30f);
                    Model("fern-palm", new Vector3(26f, 0f, 9f), 8f, 200f);
                    Model("fern-palm", new Vector3(40f, 0f, 22f), 11f, 110f);
                    PaintedFar("volcano", 170f, 46f, 0.42f, 0f, 0.46f, 0.56f, new Color(1f, 0.95f, 0.9f));
                    far.tint = new Color(0.16f, 0.1f, 0.09f);
                    Ridge(far, 160f, 6f, 20f, 0.08f, 2.2f);
                    skyMat.SetColor("_Zenith", new Color(0.12f, 0.06f, 0.06f));
                    skyMat.SetColor("_Horizon", new Color(0.55f, 0.22f, 0.1f));
                    skyMat.SetFloat("_Clouds", 0.6f);
                    skyMat.SetColor("_CloudColor", new Color(0.3f, 0.14f, 0.1f));
                    break;
                }
                case Layout.Cliff:
                {
                    // High on a rock pillar: other sandstone stacks and a dead tree round it, the canyon painted behind and below.
                    Model("dead-tree", new Vector3(-9f, -1.2f, 9f), 8f, 40f);
                    foreach (var (x, y, z, h, yaw) in new[] { (-20f, -14f, 22f, 16f, 0f), (22f, -12f, 26f, 14f, 120f), (-36f, -22f, 46f, 24f, 60f), (40f, -26f, 52f, 26f, 200f), (6f, -30f, 70f, 22f, 300f) })
                        Model("cliff-boulder", new Vector3(x, y, z), h, yaw);
                    PaintedFar("cliff", 210f, 48f, 0.62f, -40f, 0.52f, 0.62f, new Color(1f, 0.97f, 0.94f));
                    far.tint = new Color(0.62f, 0.5f, 0.42f);
                    Ridge(far, 200f, -40f, -10f, 0.05f, 4.4f);
                    skyMat.SetColor("_Zenith", new Color(0.42f, 0.5f, 0.66f));
                    skyMat.SetColor("_Horizon", new Color(1f, 0.78f, 0.55f));
                    skyMat.SetFloat("_Clouds", 0.4f);
                    skyMat.SetColor("_CloudColor", new Color(1f, 0.85f, 0.7f));
                    break;
                }
                case Layout.IceLake:
                {
                    // The frozen lake running back to a frozen waterfall, snowy pines along the shore, mountains and aurora painted behind.
                    // The frozen lake runs right out to the painting, whose own icy shore and cliffs then rise from it (no hill band).
                    Ground(new Color(0.8f, 0.86f, 0.92f), -0.06f, 185f);
                    PaintedFar("ice_lake", 180f, 46f, 0.4f, 0f, 0.4f, 0.43f, new Color(0.95f, 0.97f, 1f));
                    // The frozen waterfall stands back on the far shore, snowdrifts and pines banked against its sides and foot
                    // so it grows out of the bank instead of standing alone on the ice.
                    Model("frozen-waterfall", new Vector3(-10f, 0f, 70f), 26f, 0f);
                    ground.tint = new Color(0.95f, 0.97f, 1f);
                    foreach (var (x, z, rx, ry, rz) in new[] { (-10f, 64f, 16f, 2.6f, 5f), (-24f, 68f, 8f, 5f, 7f), (4f, 68f, 8f, 4.5f, 7f), (-38f, 72f, 14f, 3.5f, 8f), (20f, 74f, 14f, 3f, 8f) })
                        ground.Blob(new Vector3(x, -0.6f, z), new Vector3(rx, ry, rz), 4, 10, 2f);
                    ground.tint = Color.white;
                    foreach (var (x, z, h) in new[] { (-26f, 66f, 22f), (6f, 66f, 20f), (-34f, 74f, 26f), (14f, 76f, 24f), (-24f, 30f, 18f), (24f, 34f, 20f), (32f, 26f, 16f), (-44f, 22f, 20f) })
                        Model("snowy-pine", new Vector3(x, 0f, z), h, R(0f, 360f));
                    skyMat.SetFloat("_Stars", 1f);
                    skyMat.SetColor("_Zenith", new Color(0.05f, 0.08f, 0.18f));
                    skyMat.SetColor("_Horizon", new Color(0.3f, 0.45f, 0.55f));
                    skyMat.SetFloat("_Clouds", 0.2f);
                    skyMat.SetColor("_CloudColor", new Color(0.3f, 0.5f, 0.45f));
                    break;
                }
                case Layout.Palace:
                {
                    // A hall of ice: rows of ice pillars, chandeliers overhead, the throne on its steps at the far end.
                    Ground(new Color(0.75f, 0.82f, 0.9f), -0.06f, 120f);
                    Model("ice-throne", new Vector3(0f, 0f, 30f), 10f, 0f);
                    for (int k = 0; k < 4; k++)
                        foreach (float side in new[] { -1f, 1f })
                            Model("ice-pillar", new Vector3(side * 12f, 0f, 10f + k * 9f), 15f, side * 90f);
                    Model("ice-chandelier", new Vector3(0f, 10f, 14f), 4.5f, 0f);
                    Model("ice-chandelier", new Vector3(0f, 12f, 26f), 4.5f, 0f);
                    PaintedFar("frozen_palace", 90f, 50f, 0.36f, 0f, 0.44f, 0.52f, new Color(0.9f, 0.95f, 1f));
                    far.tint = new Color(0.36f, 0.46f, 0.58f);
                    Ridge(far, 85f, 8f, 10f, 0.01f, 1f);
                    skyMat.SetColor("_Zenith", new Color(0.08f, 0.12f, 0.2f));
                    skyMat.SetColor("_Horizon", new Color(0.3f, 0.42f, 0.55f));
                    break;
                }
                case Layout.Dino:
                {
                    // Prehistoric valley: giant redwoods, fern palms, fallen mossy logs, the waterfall and volcano painted behind.
                    Ground(new Color(0.62f, 0.62f, 0.5f), -0.04f, 175f);
                    Model("giant-redwood", new Vector3(-24f, 0f, 30f), 40f, 30f);
                    Model("giant-redwood", new Vector3(28f, 0f, 36f), 46f, 200f);
                    Model("giant-redwood", new Vector3(-46f, 0f, 52f), 44f, 120f);
                    foreach (var (x, z, h) in new[] { (-16f, 12f, 8f), (18f, 10f, 9f), (-34f, 18f, 11f), (38f, 20f, 10f), (8f, 28f, 9f) })
                        Model("fern-palm", new Vector3(x, 0f, z), h, R(0f, 360f));
                    Model("fallen-log", new Vector3(12f, 0f, 16f), 1.8f, 75f);
                    Model("fallen-log", new Vector3(-22f, 0f, 24f), 2.2f, 110f);
                    Model("fern-bush", new Vector3(-10f, 0f, 9f), 1.8f, 40f);
                    Model("fern-bush", new Vector3(11f, 0f, 9f), 1.6f, 160f);
                    // The painting starts at its river, so the painted water and mist meet the ground: no hill band in front of it.
                    PaintedFar("dino_valley", 170f, 46f, 0.47f, 0f, 0.47f, 0.5f, new Color(1f, 1f, 0.95f));
                    // A few more ferns out on the valley floor, so it isn't bare between the fight and the river.
                    foreach (var (x, z) in new[] { (-30f, 60f), (24f, 70f), (-8f, 95f), (44f, 110f), (-52f, 120f) })
                        Model("fern-palm", new Vector3(x, 0f, z), R(9f, 13f), R(0f, 360f));
                    skyMat.SetColor("_Zenith", new Color(0.5f, 0.62f, 0.72f));
                    skyMat.SetColor("_Horizon", new Color(1f, 0.92f, 0.75f));
                    skyMat.SetFloat("_Clouds", 0.4f);
                    skyMat.SetColor("_CloudColor", new Color(1f, 0.96f, 0.88f));
                    break;
                }
                default: // Boxing
                {
                    // The packed arena painted all round, light rigs hanging over the ring.
                    Ground(new Color(0.24f, 0.22f, 0.2f), -1.12f, 60f); // just under the arena floor round the raised ring
                    foreach (var (x, z) in new[] { (-5f, -3f), (5f, -3f), (-5f, 7f), (5f, 7f) })
                        Model("light-rig", new Vector3(x, 9f, z), 1.6f, 0f);
                    PaintedFar("boxing_arena", 46f, 60f, 0.12f, -1.1f, 0.16f, 0.22f, new Color(1f, 0.97f, 0.92f));
                    skyMat.SetColor("_Zenith", new Color(0.04f, 0.04f, 0.05f));
                    skyMat.SetColor("_Horizon", new Color(0.18f, 0.16f, 0.14f));
                    break;
                }
            }
            foreach (var m in new[] { groundM, rockM, farM })
                Lights(m, new Color(0.45f, 0.42f, 0.42f), new Color(0.5f, 0.45f, 0.4f), new Vector3(-0.4f, 0.7f, -0.4f));
            ground.Make(transform, "Ground", groundM);
            rock.Make(transform, "Rock", rockM);
            far.Make(transform, "Hills", farM);
        }
    }
}
