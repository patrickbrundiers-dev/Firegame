using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FireCommand.Infrastructure.Navigation
{
    /// <summary>Erzeugt zur Laufzeit ein NavMesh aus den Collidern unterhalb eines Objekts.</summary>
    public static class RuntimeNavMesh
    {
        /// <returns>Handle zum Entfernen des NavMesh über <see cref="NavMeshDataInstance.Remove"/>.</returns>
        public static NavMeshDataInstance Build(Transform root, Bounds bounds)
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(
                root, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);

            NavMeshData data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByIndex(0), sources, bounds, Vector3.zero, Quaternion.identity);
            return NavMesh.AddNavMeshData(data);
        }
    }
}
