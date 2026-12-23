using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public sealed class BuildingDestruction : MonoBehaviour, IDestructible
{
    [Header("Edificio intacto")]
    [SerializeField] private Transform intactCollision;
    [SerializeField] private MeshRenderer[] intactRenderers;

    [Header("Geometría preparada")]
    [SerializeField] private Transform sectorAnchor;
    [SerializeField] private string fractureResource;
    [SerializeField] private Transform embeddedSectors;
    [SerializeField, Min(1f)] private float sectorHealth = 12f;

    [Header("Derrumbe")]
    [SerializeField, Range(0.1f, 1f)] private float collapseFraction = 0.1f;
    [SerializeField] private NavMeshObstacle navigationObstacle;

    private const int MinimumDamageLevel = 11;
    internal const int FracturePreloadLevel = MinimumDamageLevel - 1;
    private const float FracturePreloadDistance = 60f;
    private const float FracturePreloadInterval = 1f;
    private const float DebrisLifetime = 2.5f;
    private const float DebrisTravelTime = 1.25f;
    private const float CollapseReleaseDuration = 3f;
    private const int DebrisGroupsPerFrame = 4;
    private const int DebrisPiecesPerCollapsingSector = 6;

    private static int debrisSpawnFrame = -1;
    private static int debrisGroupsSpawned;

    private BuildingFractureData fractureData;
    private Dictionary<Collider, Sector> sectorsByCollider;
    private List<Sector> registeredSectors;
    private List<Material> facadeMaterials;
    private Transform visualDebrisTemplate;
    private Transform hiddenSectors;
    private int brokenSectorCount;
    private bool collapseTriggered;
    private float collapseGroundY;
    private int fallingDebrisGroups;

    private struct DebrisPiece
    {
        public Transform Transform;
        public MeshRenderer Renderer;
        public Vector3 StartPosition;
        public Quaternion StartRotation;
        public Vector3 Velocity;
        public Vector3 TumbleAxis;
        public float Spin;
        public bool Landed;
    }

    // Todos los colliders de un sector apuntan a la misma vida.
    private sealed class Sector
    {
        public readonly Transform Root;
        public readonly Material Facade;
        public float Health;

        public Sector(Transform root, Material facade, float health)
        {
            Root = root;
            Facade = facade;
            Health = health;
        }
    }

    // Precarga una variante cercana a la vez. Los edificios que comparten diseño
    // usan el mismo recurso y mantienen sus colisiones intactas hasta recibir daño.
    internal static IEnumerator PreloadNearbyFractures(Transform player)
    {
        yield return null;

        BuildingDestruction[] buildings = FindObjectsByType<BuildingDestruction>(FindObjectsSortMode.None);
        var loadedFractures = new Dictionary<string, BuildingFractureData>();
        var wait = new WaitForSeconds(FracturePreloadInterval);
        const float distanceSquared = FracturePreloadDistance * FracturePreloadDistance;

        while (player)
        {
            Vector3 playerPosition = player.position;
            bool hasDistantBuildings = false;

            foreach (BuildingDestruction building in buildings)
            {
                if (!building || building.fractureData || string.IsNullOrEmpty(building.fractureResource))
                {
                    continue;
                }

                string resourcePath = building.fractureResource;
                if (loadedFractures.TryGetValue(resourcePath, out BuildingFractureData data))
                {
                    building.fractureData = data;
                    continue;
                }

                if ((building.transform.position - playerPosition).sqrMagnitude > distanceSquared)
                {
                    hasDistantBuildings = true;
                    continue;
                }

                ResourceRequest request = Resources.LoadAsync<BuildingFractureData>(resourcePath);
                yield return request;
                data = request.asset as BuildingFractureData;
                loadedFractures.Add(resourcePath, data);

                if (building && !building.fractureData)
                {
                    building.fractureData = data;
                }
            }

            if (!hasDistantBuildings)
            {
                yield break;
            }

            yield return wait;
        }
    }

    public bool AcceptsHitFrom(Collider hitCollider)
    {
        if (collapseTriggered || !isActiveAndEnabled || !hitCollider || string.IsNullOrEmpty(fractureResource))
        {
            return false;
        }

        if (sectorsByCollider == null)
        {
            return intactCollision && hitCollider.transform.IsChildOf(intactCollision);
        }

        return sectorsByCollider.TryGetValue(hitCollider, out Sector sector) && sector.Health > 0f;
    }

    public DamageResult TakeDamage(DamageInfo damage)
    {
        if (collapseTriggered || !Application.isPlaying || !isActiveAndEnabled || !damage.HasDestructibleDamage ||
            (damage.HitCollider && !AcceptsHitFrom(damage.HitCollider)))
        {
            return default;
        }

        PlayerDestructionPoints progression = damage.Attacker
            ? damage.Attacker.GetComponentInParent<PlayerDestructionPoints>()
            : null;

        if (progression == null || progression.CurrentLevel < MinimumDamageLevel)
        {
            return default;
        }

        if (sectorsByCollider == null && !ActivateSectors())
        {
            return default;
        }

        // Si el golpe tocó la colisión intacta, busca el sector por el punto de impacto.
        if (!damage.HitCollider || !sectorsByCollider.TryGetValue(damage.HitCollider, out Sector sector))
        {
            sector = FindClosestSector(damage.Point);
        }

        if (sector == null || sector.Health <= 0f)
        {
            return default;
        }

        float applied = damage.DamageToDestructible(sector.Health);
        sector.Health -= applied;

        bool broken = sector.Health <= 0f;
        if (broken)
        {
            sector.Root.gameObject.SetActive(false);
            RevealFracture();
            RegisterBrokenSector(sector, damage);
        }

        return new DamageResult(applied, broken);
    }

    private void RegisterBrokenSector(Sector brokenSector, DamageInfo damage)
    {
        brokenSectorCount++;
        int sectorsNeeded = Mathf.CeilToInt(registeredSectors.Count * collapseFraction);

        if (brokenSectorCount < sectorsNeeded)
        {
            StartCoroutine(ReleaseVisualDebris(brokenSector, damage.Direction));
            return;
        }

        collapseTriggered = true;
        StartCoroutine(CollapseBuilding(brokenSector, damage));
    }

    private IEnumerator CollapseBuilding(Sector triggeringSector, DamageInfo triggeringHit)
    {
        Transform collapseDebris = new GameObject("Escombros del derrumbe").transform;
        collapseDebris.SetParent(triggeringSector.Root.parent, false);
        StartCoroutine(ReleaseVisualDebris(triggeringSector, triggeringHit.Direction, collapseDebris));

        var standingSectors = new List<Sector>(registeredSectors);
        standingSectors.RemoveAll(sector => sector.Health <= 0f);
        standingSectors.Sort((a, b) => a.Root.position.y.CompareTo(b.Root.position.y));

        float secondsBetweenSectors = CollapseReleaseDuration / Mathf.Max(1, standingSectors.Count - 1);
        var wait = new WaitForSeconds(secondsBetweenSectors);

        for (int i = 0; i < standingSectors.Count; i++)
        {
            if (i > 0)
            {
                yield return wait;
            }

            Sector sector = standingSectors[i];
            sector.Health = 0f;
            sector.Root.gameObject.SetActive(false);
            StartCoroutine(ReleaseVisualDebris(sector, Vector3.zero, collapseDebris, limitPieces: true));
        }

        if (navigationObstacle)
        {
            navigationObstacle.enabled = false;
        }

        PlayerHealth attackerHealth = triggeringHit.Attacker
            ? triggeringHit.Attacker.GetComponentInParent<PlayerHealth>()
            : null;

        if (attackerHealth)
        {
            attackerHealth.HealOnDestruction();
        }

        yield return new WaitUntil(() => fallingDebrisGroups == 0);
        FadeAndRemoveDebris(collapseDebris, RendererFade.DefaultDuration);
    }

    private bool ActivateSectors()
    {
        if (!intactCollision || !sectorAnchor || string.IsNullOrEmpty(fractureResource) ||
            intactRenderers == null || intactRenderers.Length == 0)
        {
            return false;
        }

        if (!fractureData)
        {
            fractureData = Resources.Load<BuildingFractureData>(fractureResource);
        }

        Transform sectorTemplate = embeddedSectors ? embeddedSectors : fractureData?.Sectors;

        if (!sectorTemplate)
        {
            return false;
        }

        Collider[] originalColliders = intactCollision.GetComponentsInChildren<Collider>(true);
        bool hasWallJump = false;

        foreach (Collider collider in originalColliders)
        {
            if (collider.TryGetComponent<WallJumpSurface>(out _))
            {
                hasWallJump = true;
                break;
            }
        }

        Transform fractured = embeddedSectors ? embeddedSectors : Instantiate(sectorTemplate, sectorAnchor);
        var lookup = new Dictionary<Collider, Sector>();
        var sectors = new List<Sector>(fractured.childCount);
        var sectorColliders = new List<Collider>();

        foreach (Transform sectorRoot in fractured)
        {
            Material facade = GetFacadeMaterial(sectorRoot.name);

            // La fachada original sigue visible hasta que se desprenda el primer sector.
            if (sectorRoot.TryGetComponent<MeshRenderer>(out var renderer))
            {
                renderer.enabled = false;
                SetFacadeMaterial(renderer, facade);
            }

            sectorRoot.GetComponentsInChildren(true, sectorColliders);
            if (sectorColliders.Count == 0)
            {
                continue;
            }

            var sector = new Sector(sectorRoot, facade, sectorHealth);
            sectors.Add(sector);
            foreach (Collider collider in sectorColliders)
            {
                lookup.Add(collider, sector);

                if (hasWallJump && !collider.TryGetComponent<WallJumpSurface>(out _))
                {
                    collider.gameObject.AddComponent<WallJumpSurface>();
                }
            }
        }

        if (lookup.Count == 0)
        {
            if (!embeddedSectors)
            {
                Destroy(fractured.gameObject);
            }

            return false;
        }

        sectorsByCollider = lookup;
        registeredSectors = sectors;
        visualDebrisTemplate = fractureData?.VisualDebris;

        foreach (Collider collider in originalColliders)
        {
            collider.enabled = false;
        }

        hiddenSectors = fractured;
        fractured.gameObject.SetActive(true);
        return true;
    }

    private void RevealFracture()
    {
        if (!hiddenSectors)
        {
            return;
        }

        collapseGroundY = intactRenderers[0].bounds.min.y;

        foreach (MeshRenderer renderer in intactRenderers)
        {
            collapseGroundY = Mathf.Min(collapseGroundY, renderer.bounds.min.y);
            renderer.enabled = false;
        }

        foreach (Transform sectorRoot in hiddenSectors)
        {
            if (sectorRoot.gameObject.activeSelf && sectorRoot.TryGetComponent<MeshRenderer>(out var renderer))
            {
                renderer.enabled = true;
            }
        }

        hiddenSectors = null;
    }

    private Sector FindClosestSector(Vector3 point)
    {
        Sector closestSector = null;
        float closestDistance = float.PositiveInfinity;

        foreach (var entry in sectorsByCollider)
        {
            if (entry.Value.Health <= 0f)
            {
                continue;
            }

            Collider collider = entry.Key;
            // La caja del collider da un límite inferior sin consultar su malla convexa.
            if (collider.enabled && collider.gameObject.activeInHierarchy &&
                collider.bounds.SqrDistance(point) >= closestDistance)
            {
                continue;
            }

            Vector3 closest = Physics.ClosestPoint(
                point,
                collider,
                collider.transform.position,
                collider.transform.rotation
            );

            float distance = (closest - point).sqrMagnitude;

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestSector = entry.Value;
                if (distance == 0f)
                {
                    break;
                }
            }
        }

        return closestSector;
    }

    private Material GetFacadeMaterial(string sectorName)
    {
        // Sector_02_XX pertenece a la segunda pieza visual de un edificio doble.
        if (intactRenderers.Length > 1 && sectorName.Length > 9 &&
            int.TryParse(sectorName.Substring(7, 2), out int visualIndex) &&
            visualIndex > 0 && visualIndex <= intactRenderers.Length)
        {
            return intactRenderers[visualIndex - 1].sharedMaterial;
        }

        return intactRenderers[0].sharedMaterial;
    }

    private void SetFacadeMaterial(MeshRenderer renderer, Material facade)
    {
        if (!renderer || !facade || renderer.sharedMaterial == facade)
        {
            return;
        }

        facadeMaterials ??= new List<Material>(2);
        renderer.GetSharedMaterials(facadeMaterials);
        if (facadeMaterials.Count > 0)
        {
            facadeMaterials[0] = facade;
            renderer.SetSharedMaterials(facadeMaterials);
        }
    }

    private IEnumerator ReleaseVisualDebris(Sector sector, Vector3 direction,
        Transform collapseDebris = null, bool limitPieces = false)
    {
        Transform template = visualDebrisTemplate ? visualDebrisTemplate.Find(sector.Root.name) : null;
        if (!template)
        {
            yield break;
        }

        bool fromCollapse = collapseDebris != null;
        if (fromCollapse)
        {
            fallingDebrisGroups++;
        }

        // El daño ya se aplicó. Todos los edificios comparten un límite
        // de grupos de escombros que pueden crearse en un fotograma.
        do
        {
            yield return null;
        }
        while (Time.timeScale <= 0f || !TryReserveDebrisGroup());

        Transform parent = collapseDebris ? collapseDebris : sector.Root.parent;
        Transform debris = CreateDebrisGroup(template, parent, limitPieces);
        debris.SetLocalPositionAndRotation(sector.Root.localPosition, sector.Root.localRotation);
        debris.localScale = sector.Root.localScale;

        if (!fromCollapse)
        {
            FadeAndRemoveDebris(debris, DebrisLifetime);
        }

        yield return ScatterDebris(debris, sector.Facade, direction, fromCollapse);

        if (fromCollapse)
        {
            fallingDebrisGroups--;
        }
    }

    private static bool TryReserveDebrisGroup()
    {
        if (debrisSpawnFrame != Time.frameCount)
        {
            debrisSpawnFrame = Time.frameCount;
            debrisGroupsSpawned = 0;
        }

        if (debrisGroupsSpawned >= DebrisGroupsPerFrame)
        {
            return false;
        }

        debrisGroupsSpawned++;
        return true;
    }

    private static Transform CreateDebrisGroup(Transform template, Transform parent, bool limitPieces)
    {
        if (!limitPieces || template.childCount <= DebrisPiecesPerCollapsingSector)
        {
            return Instantiate(template, parent);
        }

        // Toma fragmentos a lo largo de todo el grupo en vez de clonarlo completo.
        Transform debris = new GameObject(template.name).transform;
        debris.SetParent(parent, false);
        for (int i = 0; i < DebrisPiecesPerCollapsingSector; i++)
        {
            int sourceIndex = i * (template.childCount - 1) / (DebrisPiecesPerCollapsingSector - 1);
            Instantiate(template.GetChild(sourceIndex), debris, false);
        }

        return debris;
    }

    private void FadeAndRemoveDebris(Transform debris, float lifetime)
    {
        debris.gameObject.AddComponent<RendererFade>()
            .Play(lifetime, RendererFade.DefaultDuration, null);

        Destroy(debris.gameObject, lifetime);
    }

    private IEnumerator ScatterDebris(Transform root, Material facade, Vector3 direction, bool settleOnGround)
    {
        int count = root.childCount;
        var bounds = new Bounds(root.position, Vector3.zero);
        var pieces = new DebrisPiece[count];

        for (int i = 0; i < count; i++)
        {
            Transform piece = root.GetChild(i);
            MeshRenderer renderer = piece.GetComponent<MeshRenderer>();
            pieces[i].Transform = piece;
            pieces[i].Renderer = renderer;
            if (renderer)
            {
                SetFacadeMaterial(renderer, facade);
                bounds.Encapsulate(renderer.bounds);
            }
        }

        float gravity = Mathf.Max(0.1f, -Physics.gravity.y);
        float travelTime = DebrisTravelTime;
        float spreadSpeed = Mathf.Clamp(bounds.size.magnitude * 0.55f, 3f, 14f);
        float spinScale = 1f;

        if (settleOnGround)
        {
            direction = Vector3.ProjectOnPlane(direction, Vector3.up) * 0.3f;
            spreadSpeed *= 0.35f;
            spinScale = 0.65f;
            float height = Mathf.Max(0f, bounds.max.y - collapseGroundY);
            travelTime += Mathf.Sqrt(2f * height / gravity);
        }

        Vector3 sideways = Vector3.Cross(Vector3.up, direction).normalized;

        for (int i = 0; i < count; i++)
        {
            Transform piece = pieces[i].Transform;
            pieces[i].StartPosition = piece.position;
            pieces[i].StartRotation = piece.rotation;

            float slot = count > 1 ? 2f * i / (count - 1) - 1f : 0f;
            Vector3 spread = pieces[i].StartPosition - bounds.center;
            if (settleOnGround)
            {
                spread.y = 0f;
            }

            Vector3 fan = sideways * (slot * 0.45f);
            float lift = settleOnGround ? 0.4f : Mathf.Lerp(1.5f, 2.3f, (slot + 1f) * 0.5f);
            pieces[i].Velocity = direction * 3f + (spread.normalized + fan) * spreadSpeed + Vector3.up * lift;
            pieces[i].TumbleAxis = new Vector3(1f, slot, i % 2 == 0 ? 0.75f : -0.75f);
            pieces[i].Spin = Mathf.Lerp(100f, 170f, i / Mathf.Max(1f, count - 1f)) * spinScale;
        }

        int piecesMoving = count;
        float groundY = collapseGroundY + 0.03f;

        for (float time = 0f; time < travelTime && piecesMoving > 0; time += Time.deltaTime)
        {
            Vector3 gravityOffset = Vector3.down * (0.5f * gravity * time * time);
            for (int i = 0; i < count; i++)
            {
                DebrisPiece piece = pieces[i];
                if (piece.Landed)
                {
                    continue;
                }

                Vector3 position = piece.StartPosition + piece.Velocity * time + gravityOffset;
                Quaternion orientation =
                    Quaternion.AngleAxis(piece.Spin * time, piece.TumbleAxis) * piece.StartRotation;
                piece.Transform.SetPositionAndRotation(position, orientation);

                if (settleOnGround && piece.Velocity.y <= gravity * time)
                {
                    float bottomY = piece.Renderer ? piece.Renderer.bounds.min.y : position.y;
                    if (bottomY <= groundY)
                    {
                        piece.Transform.position = position + Vector3.up * (groundY - bottomY);
                        pieces[i].Landed = true;
                        piecesMoving--;
                    }
                }
            }

            yield return null;
        }
    }
}
