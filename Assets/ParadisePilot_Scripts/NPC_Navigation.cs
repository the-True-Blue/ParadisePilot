using ParadisePilot.Core;
using System;
using UnityEngine;

public class NPC_Navigation : MonoBehaviour
{
    public Transform target;
    [Range(0f, 360f)] public float dps = 50f;
    [Range(0f, 1f)] public float speedDampener = 1f;

    private PlanetDescriptor planet;
    
    public enum Direction
    {
        North,
        South,
        East,
        West,
        Northwest,
        Northeast,
        Southwest,
        Southeast
    }
    [SerializeField] private Direction direction;

    public Vector3 TargetVector
    {
        get
        {
            return direction switch
            {
                Direction.North => Vector3.up,
                Direction.South => Vector3.down,
                Direction.East => Vector3.right,
                Direction.West => Vector3.left,
                Direction.Northwest => (Vector3.up + Vector3.left).normalized,
                Direction.Northeast => (Vector3.up + Vector3.right).normalized,
                Direction.Southwest => (Vector3.down + Vector3.left).normalized,
                Direction.Southeast => (Vector3.down + Vector3.right).normalized,
                _ => Vector3.zero
            };
        }
    }

    private void Start()
    {
        planet = PlanetDescriptor.Instance;
        if (planet == null)
        {
            Debug.LogWarning("[NPC_Navigation] No PlanetDescriptor found. Ensure one exists in the scene.");
        }
    }

    // Update is called once per frame
    void Update()
    {
        transform.RotateAround(target.position, TargetVector, dps * speedDampener * Time.deltaTime);
    }

    private void FixedUpdate()
    {
        if (planet == null)
        {
            planet = PlanetDescriptor.Instance;
            if (planet == null) return;
        }

        Vector3 planetUp = planet.GetUpVector(transform.position);
        ApplySphericalOrientation(planetUp);
    }

    private void ApplySphericalOrientation(Vector3 planetUp)
    {
        // Continuously reorient the root body so its 'up' points along planet-normal
        transform.rotation = SphericalMath.AlignToPlanetNormal(transform.rotation, planetUp);
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player"))
        {
            Debug.Log("Player has entered the airspace above " + this.name + ".");
        }
    }
}
