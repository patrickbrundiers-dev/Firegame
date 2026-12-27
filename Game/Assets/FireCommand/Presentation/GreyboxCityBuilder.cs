using FireCommand.Domain.World;
using UnityEngine;

namespace FireCommand.Presentation
{
    /// <summary>Baut ein Stadtgebiet aus einfachen Quadern. 1 Unity-Einheit entspricht 1 Meter.</summary>
    public sealed class GreyboxCityBuilder
    {
        private readonly Material _baseMaterial;

        /// <param name="baseMaterial">Vorlage, von der je Farbe eine Kopie erzeugt wird.</param>
        public GreyboxCityBuilder(Material baseMaterial)
        {
            _baseMaterial = baseMaterial;
        }

        public Transform Build(CityLayout layout)
        {
            Transform root = new GameObject("Stadtgebiet").transform;

            Material ground = Tinted(new Color(0.33f, 0.40f, 0.35f));
            CreateBox(root, "Boden", new Vector3(0, -0.5f, 0),
                new Vector3((float)layout.Width, 1, (float)layout.Depth), ground);

            Material road = Tinted(new Color(0.26f, 0.26f, 0.27f));
            foreach (RoadSegment segment in layout.Roads.Segments)
                CreateRoad(root, layout, segment, road);

            foreach (Building building in layout.Buildings)
            {
                var size = new Vector3((float)building.Width, (float)building.Height, (float)building.Depth);
                CreateBox(root, building.Id, ToWorld(building.Center, size.y / 2), size, Tinted(ColorOf(building.Kind)));
            }

            Material hydrantMaterial = Tinted(new Color(0.15f, 0.45f, 0.85f));
            foreach (Hydrant hydrant in layout.Hydrants)
                CreateBox(root, hydrant.Id, ToWorld(hydrant.Position, 0.5f), new Vector3(0.4f, 1, 0.4f), hydrantMaterial);

            return root;
        }

        private static void CreateRoad(Transform root, CityLayout layout, RoadSegment segment, Material material)
        {
            Vector3 from = ToWorld(layout.Roads.PositionOf(segment.FromId), 0.01f);
            Vector3 to = ToWorld(layout.Roads.PositionOf(segment.ToId), 0.01f);
            Vector3 along = to - from;
            float width = (float)layout.RoadWidth;

            GameObject road = CreateBox(root, $"{segment.FromId} - {segment.ToId}", (from + to) / 2,
                new Vector3(width, 0.02f, along.magnitude + width), material);
            road.transform.rotation = Quaternion.LookRotation(along);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        private Material Tinted(Color color)
        {
            return new Material(_baseMaterial) { color = color };
        }

        private static Vector3 ToWorld(MapPoint point, float height)
        {
            return new Vector3((float)point.X, height, (float)point.Z);
        }

        private static Color ColorOf(BuildingKind kind)
        {
            switch (kind)
            {
                case BuildingKind.FireStation: return new Color(0.70f, 0.15f, 0.13f);
                case BuildingKind.ApartmentBlock: return new Color(0.75f, 0.68f, 0.55f);
                case BuildingKind.Commercial: return new Color(0.45f, 0.52f, 0.60f);
                default: return new Color(0.62f, 0.60f, 0.56f);
            }
        }
    }
}
