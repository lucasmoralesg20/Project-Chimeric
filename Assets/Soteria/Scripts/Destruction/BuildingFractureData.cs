using UnityEngine;

// Una referencia por diseño. El edificio carga estas variantes cuando recibe daño.
public sealed class BuildingFractureData : ScriptableObject
{
    [SerializeField] private Transform sectors;
    [SerializeField] private Transform visualDebris;

    public Transform Sectors => sectors;
    public Transform VisualDebris => visualDebris;
}
