using ParadisePilot.Core;
using UnityEngine;

public class Adjust_Environment : MonoBehaviour
{
    public Transform target;

    private PlanetDescriptor planet;
    void Start()
    {
        planet = PlanetDescriptor.Instance;
        if (planet == null)
        {
            Debug.LogWarning("[Environment] No PlanetDescriptor found. Ensure one exists in the scene.");
        }

        Vector3 planetUp = planet.GetUpVector(transform.position);
        ApplySphericalOrientation(planetUp);
    }

    private void ApplySphericalOrientation(Vector3 planetUp)
    {
        // Continuously reorient the root body so its 'up' points along planet-normal
        transform.rotation = SphericalMath.AlignToPlanetNormal(transform.rotation, planetUp);
    }
}
