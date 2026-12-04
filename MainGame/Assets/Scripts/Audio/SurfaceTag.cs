using UnityEngine;

namespace TacticalFPS
{
    public enum SurfaceMaterial { Concrete, Metal, Wood, Drywall, Gravel }

    /// <summary>
    /// Tags world surfaces for P6 surface-aware footsteps and P3 simple bullet penetration cost.
    /// </summary>
    public class SurfaceTag : MonoBehaviour
    {
        [SerializeField] private SurfaceMaterial materialType = SurfaceMaterial.Concrete;
        [SerializeField, Range(0, 4)] private int penetrationCost = 3;

        public SurfaceMaterial MaterialType => materialType;
        public int PenetrationCost => penetrationCost;

        public void Configure(SurfaceMaterial matType, int penCost)
        {
            materialType = matType;
            penetrationCost = penCost;
        }
    }
}
