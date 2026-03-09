using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;

public class GameController : MonoBehaviour
{
    public Sprite sandSprite;
    public Sprite grassSprite;
    public Sprite woodSprite;
    public GameObject gridCellPrefab;
    public PlayerController playerController;
    public GameObject soldierPrefab;
    public GameObject rockPrefab;
    [Header("Random map projectiles (e.g. assign arrow/fireball prefabs)")]
    public GameObject[] projectilePrefabs;
    [Header("Pickups - assign prefab per type (sprite set on prefab)")]
    public GameObject[] commonPickupPrefabs;
    public GameObject[] rarePickupPrefabs;
    [Header("Fish - separate from other pickups, scattered on map and in death drops")]
    public GameObject fishPrefab;
    public Sprite[] soldierSprites;
    public TMP_Text instructionsText;
    public TMP_Text messagesDeliveredText;
    public TMP_Text healthText;
    public TMP_Text pickupText;
    public GameObject pickupTextBackground;
    public Image headImage;
    public Image backImage;
    public Image leftHandImage;
    public Image rightHandImage;
    public Image leftFootImage;
    public Image rightFootImage;
    public Transform moveControls;
    public Transform diagonalMoveControls;
    public TMP_Text stepsRemainingText;
    public TMP_Text hungerText;
    public Transform compassArrow;
    public GameObject gameOverScreen;
    public AudioSource audioSource;
    public AudioClip gameOverSound;
    public AudioClip eatFishSound;
    public AudioClip messageDeliveredSound;
    int messagesDeliveredCount = 0;
    const int HungerMax = 50;
    int hunger = 0;
    int stepsWhileStarving = 0;
    float cellSize = 1f;

    GameObject pendingPickup;
    bool awaitingPlacementInput;
    bool hasBack, hasLeftHand, hasRightHand, hasHead, hasLeftFoot, hasRightFoot;
    Pickup.PickupType? equippedBack, equippedLeftHand, equippedRightHand, equippedHead, equippedLeftFoot, equippedRightFoot;
    int? backShieldDurability, leftHandShieldDurability, rightHandShieldDurability;

    static readonly string[] SoldierNames = {
        "Captain Garfield", "Sergeant Webb", "Lieutenant Moss", "Corporal Hale", "Major Shaw",
        "Captain Lance", "Colonel Reed", "Lieutenant Cross", "Sergeant Pike", "Captain Holt",
        "Sergeant Blake", "Lieutenant Hayes", "Corporal Finch", "Major Croft", "Captain Doyle",
        "Colonel Nash", "Sergeant Wade", "Lieutenant Burke", "Corporal Kent", "Major Sloane",
        "Captain Mercer", "Sergeant Frost", "Lieutenant Gray", "Corporal Stone", "Colonel Wells",
        "Captain Rhodes", "Sergeant Clay", "Lieutenant Fox", "Corporal Marsh", "Major Brooks",
        "Captain Shaw", "Sergeant Lane", "Lieutenant Cole", "Corporal Dunn", "Colonel Price",
        "Captain Rowe", "Sergeant Hunt", "Lieutenant Ford", "Corporal Page", "Major Dean"
    };

    Color lightColor = Color.white;
    Color darkColor = new Color(0.95f, 0.95f, 0.95f);

    int gridWidth = 80;
    int mainIslandHeight = 80;

    float noiseScale = 0.08f;
    float islandFill = 0.5f;

    const int DockWidth = 3;
    const int DockHeightMin = 8;
    const int DockHeightMax = 12;
    const int DockYOffset = 5;

    int dockHeight;
    int GridHeight => mainIslandHeight;
    int DockStartY => DockYOffset;
    private Transform gridContainer;
    private bool[,] islandMask;
    private Vector2Int dockCenterCell;
    private List<GameObject> spawnedSoldiers = new List<GameObject>();
    private List<GameObject> spawnedRocks = new List<GameObject>();
    private List<GameObject> spawnedPickups = new List<GameObject>();
    private List<GameObject> dockStarterPickups = new List<GameObject>();
    public List<Projectile> projectiles = new List<Projectile>();
    int projectilesMovingCount;
    int projectilesFinishedCount;
    Vector2Int playerFromCell;
    Soldier currentMessageTarget;
    int initialSoldierCount;

    /// <summary>World position of the dock center (player start).</summary>
    public Vector2 DockCenterWorld => CellToWorld(dockCenterCell);

    private void Awake()
    {
        GenerateGrid();
    }

    private bool[,] GenerateIslandMask()
    {
        dockHeight = Random.Range(DockHeightMin, DockHeightMax + 1);
        int totalHeight = GridHeight;
        float seedX = Random.Range(0f, 1000f);
        float seedY = Random.Range(0f, 1000f);
        float islandCenterX = (gridWidth - 1) * 0.5f;
        float islandCenterY = (mainIslandHeight - 1) * 0.5f;
        float maxDist = Mathf.Max((gridWidth - 1) * 0.5f, (mainIslandHeight - 1) * 0.5f);

        bool[,] mask = new bool[gridWidth, totalHeight];

        // Island: organic blob in rows 0 to mainIslandHeight - 1 (dock will overlap bottom)
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < totalHeight; y++)
            {
                float dx = x - islandCenterX;
                float dy = y - islandCenterY;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);

                float noise = Mathf.PerlinNoise(seedX + x * noiseScale, seedY + y * noiseScale);
                float angleNoise = Mathf.PerlinNoise(seedX + angle * 3f, seedY) * 0.3f;

                float radius = (0.3f + islandFill * 0.4f + noise * 0.35f + angleNoise) * maxDist;
                mask[x, y] = dist < radius;
            }
        }

        int islandCenterYCell = mainIslandHeight / 2;
        int dockCenterX = gridWidth / 2;
        KeepOnlyConnectedToDock(mask, dockCenterX, islandCenterYCell);

        dockCenterCell = new Vector2Int(dockCenterX, DockStartY);
        return mask;
    }

    private void KeepOnlyConnectedToDock(bool[,] mask, int startX, int startY)
    {
        int w = mask.GetLength(0);
        int h = mask.GetLength(1);
        bool[,] connected = new bool[w, h];
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(new Vector2Int(startX, startY));
        connected[startX, startY] = true;

        int[] dx = { -1, 1, 0, 0 };
        int[] dy = { 0, 0, -1, 1 };

        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            for (int i = 0; i < 4; i++)
            {
                int nx = p.x + dx[i];
                int ny = p.y + dy[i];
                if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                if (connected[nx, ny] || !mask[nx, ny]) continue;
                connected[nx, ny] = true;
                queue.Enqueue(new Vector2Int(nx, ny));
            }
        }

        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                mask[x, y] = connected[x, y];
    }

    public Vector2 CellToWorld(Vector2Int cell)
    {
        float offsetX = (gridWidth - 1) * cellSize * 0.5f;
        float offsetY = (GridHeight - 1) * cellSize * 0.5f;
        return new Vector2(
            cell.x * cellSize - offsetX,
            cell.y * cellSize - offsetY
        );
    }

    /// <summary>Converts a world position to grid cell coordinates.</summary>
    public Vector2Int WorldToCell(Vector2 worldPos)
    {
        float offsetX = (gridWidth - 1) * cellSize * 0.5f;
        float offsetY = (GridHeight - 1) * cellSize * 0.5f;
        return new Vector2Int(
            Mathf.RoundToInt((worldPos.x + offsetX) / cellSize),
            Mathf.RoundToInt((worldPos.y + offsetY) / cellSize)
        );
    }

    /// <summary>True if this grid position has a cell (island or dock) the player can stand on.</summary>
    public bool IsValidCell(int x, int y)
    {
        if (x < 0 || x >= gridWidth || y < 0 || y >= GridHeight) return false;
        return islandMask[x, y] || IsDockCell(x, y);
    }

    /// <summary>True if a soldier is occupying this cell.</summary>
    public bool HasSoldierAtCell(int x, int y)
    {
        spawnedSoldiers.RemoveAll(s => s == null);
        foreach (var s in spawnedSoldiers)
        {
            Vector2Int c = WorldToCell(s.transform.position);
            if (c.x == x && c.y == y) return true;
        }
        return false;
    }

    public bool HasRockAtCell(int x, int y)
    {
        spawnedRocks.RemoveAll(r => r == null);
        foreach (var r in spawnedRocks)
        {
            Vector2Int c = WorldToCell(r.transform.position);
            if (c.x == x && c.y == y) return true;
        }
        return false;
    }

    public bool HasPickupAtCell(int x, int y)
    {
        return GetPickupAtCell(x, y) != null;
    }

    public GameObject GetPickupAtCell(int x, int y)
    {
        spawnedPickups.RemoveAll(p => p == null);
        foreach (var p in spawnedPickups)
        {
            Vector2Int c = WorldToCell(p.transform.position);
            if (c.x == x && c.y == y) return p;
        }
        return null;
    }

    private bool IsEdgeCell(int x, int y)
    {
        if (!islandMask[x, y]) return false;

        int[] dx = { -1, 1, 0, 0 };
        int[] dy = { 0, 0, -1, 1 };
        // Depth 1: adjacent to non-land
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dx[i];
            int ny = y + dy[i];
            if (nx < 0 || nx >= gridWidth || ny < 0 || ny >= GridHeight)
                return true;
            if (!islandMask[nx, ny])
                return true;
        }
        // Depth 2: adjacent to a cell that is adjacent to non-land
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dx[i];
            int ny = y + dy[i];
            if (nx < 0 || nx >= gridWidth || ny < 0 || ny >= GridHeight) continue;
            if (!islandMask[nx, ny]) continue;
            for (int j = 0; j < 4; j++)
            {
                int nnx = nx + dx[j];
                int nny = ny + dy[j];
                if (nnx < 0 || nnx >= gridWidth || nny < 0 || nny >= GridHeight)
                    return true;
                if (!islandMask[nnx, nny])
                    return true;
            }
        }
        return false;
    }

    private bool IsDockCell(int x, int y)
    {
        int dockCenterX = gridWidth / 2;
        int dockMinX = dockCenterX - DockWidth / 2;
        int dockMaxX = dockCenterX + DockWidth / 2;
        return y >= DockStartY && y < DockStartY + dockHeight && x >= dockMinX && x <= dockMaxX;
    }

    private void SpawnGrid()
    {
        if (gridContainer != null)
        {
            foreach (Transform child in gridContainer)
                Destroy(child.gameObject);
            Destroy(gridContainer.gameObject);
        }

        gridContainer = new GameObject("Grid").transform;
        gridContainer.SetParent(transform);
        gridContainer.localPosition = Vector3.zero;

        float offsetX = (gridWidth - 1) * cellSize * 0.5f;
        float offsetY = (GridHeight - 1) * cellSize * 0.5f;

        // 1. Spawn island cells (skip dock region — dock will replace those)
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < GridHeight; y++)
            {
                if (!islandMask[x, y]) continue;
                if (IsDockCell(x, y)) continue;

                Vector3 position = new Vector3(
                    x * cellSize - offsetX,
                    y * cellSize - offsetY,
                    0f
                );

                GameObject cell = Instantiate(gridCellPrefab, position, Quaternion.identity, gridContainer);
                cell.name = $"Cell_{x}_{y}";

                bool isEdge = IsEdgeCell(x, y);
                if (isEdge && sandSprite != null)
                    cell.GetComponent<GridTile>().SetBaseSprite(sandSprite);
                else if (grassSprite != null)
                    cell.GetComponent<GridTile>().SetBaseSprite(grassSprite);

                bool isLight = (x + y) % 2 == 0;
                SetCellColor(cell, isLight ? lightColor : darkColor);
            }
        }

        // 2. Spawn dock: 3 wide × dockHeight tall, overlapping bottom of island (replaces island cells there)
        int dockCenterX = gridWidth / 2;
        int dockMinX = dockCenterX - DockWidth / 2;
        int dockMaxX = dockCenterX + DockWidth / 2;
        for (int x = dockMinX; x <= dockMaxX; x++)
        {
            for (int y = DockStartY; y < DockStartY + dockHeight; y++)
            {
                Vector3 position = new Vector3(
                    x * cellSize - offsetX,
                    y * cellSize - offsetY,
                    0f
                );

                GameObject cell = Instantiate(gridCellPrefab, position, Quaternion.identity, gridContainer);
                cell.name = $"Dock_{x}_{y}";

                if (woodSprite != null)
                    cell.GetComponent<GridTile>().SetBaseSprite(woodSprite);

                bool isLight = (x + y) % 2 == 0;
                SetCellColor(cell, isLight ? lightColor : darkColor);
            }
        }
    }

    private static void SetCellColor(GameObject cell, Color color)
    {
        var spriteRenderer = cell.GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.color = color;
            return;
        }

        var renderer = cell.GetComponent<Renderer>();
        if (renderer != null && renderer.sharedMaterial != null)
        {
            renderer.material.color = color;
        }
    }

    public void GenerateGrid()
    {
        Debug.Log("Generating grid");
        currentMessageTarget = null;
        foreach (var s in spawnedSoldiers)
            if (s != null) Destroy(s);
        foreach (var r in spawnedRocks)
            if (r != null) Destroy(r);
        foreach (var p in spawnedPickups)
            if (p != null) Destroy(p);
        foreach (var p in projectiles)
            if (p != null && p.gameObject != null) Destroy(p.gameObject);
        projectiles.Clear();
        spawnedSoldiers.Clear();
        spawnedRocks.Clear();
        spawnedPickups.Clear();
        dockStarterPickups.Clear();
        pendingPickup = null;
        awaitingPlacementInput = false;
        hasBack = hasLeftHand = hasRightHand = hasHead = hasLeftFoot = hasRightFoot = false;
        equippedBack = equippedLeftHand = equippedRightHand = equippedHead = equippedLeftFoot = equippedRightFoot = null;
        backShieldDurability = leftHandShieldDurability = rightHandShieldDurability = null;
        pickupText.text = "";
        pickupTextBackground.SetActive(false);
        if (playerController != null) playerController.ResetEquipped();
        if (playerController != null)
        {
            playerController.health = GetEffectiveMaxHealth();
            UpdateHealthDisplay();
        }
        hunger = 0;
        stepsWhileStarving = 0;
        UpdateHungerDisplay();
        islandMask = GenerateIslandMask();
        SpawnGrid();
        Vector2 start = DockCenterWorld;
        playerController.transform.position = new Vector3(start.x, start.y, playerController.transform.position.z);
        playerFromCell = WorldToCell(playerController.transform.position);
        AddSoldiers();
        initialSoldierCount = spawnedSoldiers.Count;
        AddRocks();
        AddPickups();
        AddFish();
        AddRandomProjectiles();
        PickNewObjective();
        UpdateMoveControlsPosition();
        stepsRemainingText.text = $"Steps: 1/1";
        hungerText.text = $"Hunger: 0/{HungerMax}";
    }

    void AddSoldiers()
    {
        int soldiersToAdd = Random.Range(20, 40);
        int centerX = gridWidth / 2;
        int centerY = GridHeight / 2;

        var validLeft = new List<Vector2Int>();
        var validRight = new List<Vector2Int>();
        var validBottom = new List<Vector2Int>();
        var validTop = new List<Vector2Int>();
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < GridHeight; y++)
            {
                if (!IsValidCell(x, y)) continue;
                if (IsDockCell(x, y)) continue;
                if (new Vector2Int(x, y) == dockCenterCell) continue;
                if (y < centerY - 10)
                    validBottom.Add(new Vector2Int(x, y));
                else if (y > centerY + 10)
                    validTop.Add(new Vector2Int(x, y));
                else if (x < centerX - 10)
                    validLeft.Add(new Vector2Int(x, y));
                else if (x > centerX + 10)
                    validRight.Add(new Vector2Int(x, y));
            }
        }

        var usedYLeft = new HashSet<int>();
        for (int i = 0; i < soldiersToAdd; i++)
        {
            var candidates = new List<Vector2Int>();
            foreach (var c in validLeft)
                if (!usedYLeft.Contains(c.y)) candidates.Add(c);
            if (candidates.Count == 0) break;
            var cell = candidates[Random.Range(0, candidates.Count)];
            usedYLeft.Add(cell.y);
            SpawnSoldier(cell, Vector2Int.right, 270f, 0);
        }

        var usedYRight = new HashSet<int>();
        for (int i = 0; i < soldiersToAdd; i++)
        {
            var candidates = new List<Vector2Int>();
            foreach (var c in validRight)
                if (!usedYRight.Contains(c.y)) candidates.Add(c);
            if (candidates.Count == 0) break;
            var cell = candidates[Random.Range(0, candidates.Count)];
            usedYRight.Add(cell.y);
            SpawnSoldier(cell, Vector2Int.left, 90f, 1);
        }

        var usedXBottom = new HashSet<int>();
        for (int i = 0; i < soldiersToAdd; i++)
        {
            var candidates = new List<Vector2Int>();
            foreach (var c in validBottom)
                if (!usedXBottom.Contains(c.x)) candidates.Add(c);
            if (candidates.Count == 0) break;
            var cell = candidates[Random.Range(0, candidates.Count)];
            usedXBottom.Add(cell.x);
            SpawnSoldier(cell, Vector2Int.up, 0f, 2);
        }

        var usedXTop = new HashSet<int>();
        for (int i = 0; i < soldiersToAdd; i++)
        {
            var candidates = new List<Vector2Int>();
            foreach (var c in validTop)
                if (!usedXTop.Contains(c.x)) candidates.Add(c);
            if (candidates.Count == 0) break;
            var cell = candidates[Random.Range(0, candidates.Count)];
            usedXTop.Add(cell.x);
            SpawnSoldier(cell, Vector2Int.down, 180f, 3);
        }
    }

    void AddRocks()
    {
        int rocksToAdd = Random.Range(50, 100);
        for (int i = 0; i < rocksToAdd; i++)
        {
            Vector2Int cell = new Vector2Int(Random.Range(0, gridWidth), Random.Range(0, GridHeight));
            if (!IsValidCell(cell.x, cell.y)) continue;
            if (HasSoldierAtCell(cell.x, cell.y)) continue;
            if (HasRockAtCell(cell.x, cell.y)) continue;
            if (IsOutOfBounds(cell)) continue;
            if (IsDockCell(cell.x, cell.y)) continue;
            SpawnRock(cell);
        }
    }

    void SpawnRock(Vector2Int cell)
    {
        Vector2 world = CellToWorld(cell);
        var go = Instantiate(rockPrefab, new Vector3(world.x, world.y, 0f), Quaternion.identity);
        spawnedRocks.Add(go);
    }

    void AddPickups()
    {
        int dockCenterX = gridWidth / 2;
        int pickupRowY = DockStartY + 3;
        if (commonPickupPrefabs != null && commonPickupPrefabs.Length >= 3)
        {
            var indices = new List<int>();
            for (int i = 0; i < commonPickupPrefabs.Length; i++) indices.Add(i);
            for (int i = indices.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int t = indices[i]; indices[i] = indices[j]; indices[j] = t;
            }
            for (int dx = -1; dx <= 1; dx++)
            {
                GameObject prefab = commonPickupPrefabs[indices[dx + 1]];
                if (prefab != null)
                {
                    var go = SpawnPickupWithPrefab(new Vector2Int(dockCenterX + dx, pickupRowY), prefab);
                    if (go != null) dockStarterPickups.Add(go);
                }
            }
        }
        else
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                var go = SpawnPickupAtCell(new Vector2Int(dockCenterX + dx, pickupRowY), false);
                if (go != null) dockStarterPickups.Add(go);
            }
        }

        int randomCount = Random.Range(3, 6);
        for (int i = 0; i < randomCount; i++)
        {
            Vector2Int cell = new Vector2Int(Random.Range(0, gridWidth), Random.Range(0, GridHeight));
            if (!IsValidCell(cell.x, cell.y)) continue;
            if (IsDockCell(cell.x, cell.y)) continue;
            if (cell == dockCenterCell) continue;
            if (HasSoldierAtCell(cell.x, cell.y)) continue;
            if (HasRockAtCell(cell.x, cell.y)) continue;
            if (HasPickupAtCell(cell.x, cell.y)) continue;
            bool isRare = Random.value < 0.2f;
            SpawnPickupAtCell(cell, isRare);
        }
    }

    void AddFish()
    {
        if (fishPrefab == null) return;
        int fishCount = Random.Range(55, 105);
        for (int i = 0; i < fishCount; i++)
        {
            Vector2Int cell = new Vector2Int(Random.Range(0, gridWidth), Random.Range(0, GridHeight));
            if (!IsValidCell(cell.x, cell.y)) continue;
            if (IsDockCell(cell.x, cell.y)) continue;
            if (cell == dockCenterCell) continue;
            if (HasSoldierAtCell(cell.x, cell.y)) continue;
            if (HasRockAtCell(cell.x, cell.y)) continue;
            if (HasPickupAtCell(cell.x, cell.y)) continue;
            SpawnPickupWithPrefab(cell, fishPrefab);
        }
    }

    public GameObject SpawnPickupAtCell(Vector2Int cell, bool isRare)
    {
        GameObject[] prefabs = isRare ? rarePickupPrefabs : commonPickupPrefabs;
        if (prefabs == null || prefabs.Length == 0) return null;
        GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
        if (prefab == null) return null;
        return SpawnPickupWithPrefab(cell, prefab);
    }

    GameObject SpawnPickupWithPrefab(Vector2Int cell, GameObject prefab)
    {
        if (prefab == null) return null;
        Vector2 world = CellToWorld(cell);
        var go = Instantiate(prefab, new Vector3(world.x, world.y, 0f), Quaternion.identity);
        spawnedPickups.Add(go);
        return go;
    }

    void AddRandomProjectiles()
    {
        if (projectilePrefabs == null || projectilePrefabs.Length == 0) return;
        Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        int toSpawn = 40;
        for (int i = 0; i < toSpawn; i++)
        {
            Vector2Int cell = new Vector2Int(Random.Range(0, gridWidth), Random.Range(0, GridHeight));
            if (!IsValidCell(cell.x, cell.y)) continue;
            if (IsDockCell(cell.x, cell.y)) continue;
            if (cell == dockCenterCell) continue;
            if (HasSoldierAtCell(cell.x, cell.y)) continue;
            GameObject prefab = projectilePrefabs[Random.Range(0, projectilePrefabs.Length)];
            if (prefab == null) continue;
            Vector2 world = CellToWorld(cell);
            Vector2Int dir = directions[Random.Range(0, directions.Length)];
            float angle = dir.x > 0 ? 0f : dir.x < 0 ? 180f : dir.y > 0 ? 90f : 270f;
            var go = Instantiate(prefab, new Vector3(world.x, world.y, 0f), Quaternion.Euler(0, 0, angle));
            var proj = go.GetComponent<Projectile>();
            if (proj != null)
            {
                proj.moveDirection = dir;
                proj.gameController = this;
                projectiles.Add(proj);
            }
            else
            {
                Destroy(go);
            }
        }
    }

    public bool AwaitingPlacementInput() => awaitingPlacementInput;

    public int GetEffectiveMovesPerTurn()
    {
        if (playerController == null) return 1;
        int bonus = 0;
        if (equippedLeftFoot == Pickup.PickupType.Boot) bonus += 1;
        if (equippedLeftFoot == Pickup.PickupType.GoldBoot) bonus += 2;
        if (equippedRightFoot == Pickup.PickupType.Boot) bonus += 1;
        if (equippedRightFoot == Pickup.PickupType.GoldBoot) bonus += 2;
        if (equippedBack == Pickup.PickupType.BlueCape) bonus += 1;
        if (equippedLeftHand == Pickup.PickupType.Wristband) bonus += 1;
        if (equippedRightHand == Pickup.PickupType.Wristband) bonus += 1;
        if (equippedHead == Pickup.PickupType.Headband) bonus += 1;
        return playerController.movesPerTurn + bonus;
    }

    public int GetEffectiveMaxHealth()
    {
        if (playerController == null) return 3;
        int bonus = 0;
        if (equippedHead == Pickup.PickupType.Helm) bonus += 1;
        if (equippedHead == Pickup.PickupType.GoldHelm) bonus += 2;
        return playerController.baseMaxHealth + bonus;
    }

    void ApplyHelmHealthChange(int oldMax, int currentHealth)
    {
        if (playerController == null) return;
        int newMax = GetEffectiveMaxHealth();
        int damageTaken = oldMax - currentHealth;
        playerController.health = Mathf.Clamp(newMax - damageTaken, 1, newMax);
    }

    public void UpdateHealthDisplay()
    {
        if (healthText != null && playerController != null)
            healthText.text = $"hp: {playerController.health}/{GetEffectiveMaxHealth()}";
    }

    void ClampPlayerHealthToMax()
    {
        if (playerController != null && playerController.health > GetEffectiveMaxHealth())
            playerController.health = GetEffectiveMaxHealth();
    }

    public void CheckPickupCollected()
    {
        if (playerController == null || awaitingPlacementInput) return;
        Vector2Int playerCell = WorldToCell(playerController.transform.position);
        GameObject pickup = GetPickupAtCell(playerCell.x, playerCell.y);
        if (pickup == null) return;
        var p = pickup.GetComponent<Pickup>();
        if (p == null) return;
        Sprite sprite = pickup.GetComponent<SpriteRenderer>()?.sprite;

        if (p.pickupType == Pickup.PickupType.Fish)
        {
            audioSource.PlayOneShot(eatFishSound);
            hunger = 0;
            stepsWhileStarving = 0;
            UpdateHungerDisplay();
            ConsumePickup(pickup);
            return;
        }

        if (p.pickupType == Pickup.PickupType.Helm || p.pickupType == Pickup.PickupType.GoldHelm)
        {
            if (!hasHead && headImage != null)
            {
                int oldMax = GetEffectiveMaxHealth();
                int currentHealth = playerController != null ? playerController.health : oldMax;
                PlaceInSlot(headImage, ref hasHead, sprite);
                equippedHead = p.pickupType;
                ApplyHelmHealthChange(oldMax, currentHealth);
                if (playerController != null) playerController.EquipHead(p.pickupType);
                UpdateHealthDisplay();
                ConsumePickup(pickup);
                return;
            }
        }
        else if (p.pickupType == Pickup.PickupType.Cape || p.pickupType == Pickup.PickupType.BlueCape)
        {
            if (!hasBack && backImage != null)
            {
                PlaceInSlot(backImage, ref hasBack, sprite);
                equippedBack = p.pickupType;
                if (p.pickupType == Pickup.PickupType.Shield) backShieldDurability = 3;
                else if (p.pickupType == Pickup.PickupType.GoldShield) backShieldDurability = 5;
                if (playerController != null) playerController.EquipBack(p.pickupType);
                UpdateMoveControlsPosition();
                ConsumePickup(pickup);
                return;
            }
        }
        else if (p.pickupType == Pickup.PickupType.Headband)
        {
            if (!hasHead && headImage != null)
            {
                PlaceInSlot(headImage, ref hasHead, sprite);
                equippedHead = p.pickupType;
                if (playerController != null) playerController.EquipHead(p.pickupType);
                ClampPlayerHealthToMax();
                UpdateHealthDisplay();
                ConsumePickup(pickup);
                return;
            }
        }

        pendingPickup = pickup;
        awaitingPlacementInput = true;
        string prompt = GetPlacementPrompt(p.pickupType);
        pickupText.text = prompt;
        pickupTextBackground.SetActive(true);
    }

    string GetPlacementPrompt(Pickup.PickupType type)
    {
        string none = " (N)one";
        switch (type)
        {
            case Pickup.PickupType.Shield:
            case Pickup.PickupType.GoldShield:
                bool showNoneShield = hasBack || hasLeftHand || hasRightHand;
                return "Place shield on (B)ack, (L)eft Hand, or (R)ight Hand?" + (showNoneShield ? none : "");
            case Pickup.PickupType.Spear:
            case Pickup.PickupType.GoldSpear:
                bool showNoneSpear = hasLeftHand || hasRightHand;
                return "Place spear in (L)eft Hand or (R)ight Hand?" + (showNoneSpear ? none : "");
            case Pickup.PickupType.Cape:
                return "Place cape on (B)ack?" + (hasBack ? none : "");
            case Pickup.PickupType.Helm:
            case Pickup.PickupType.GoldHelm:
                return "Place helm on (H)ead?" + (hasHead ? none : "");
            case Pickup.PickupType.Boot:
            case Pickup.PickupType.GoldBoot:
                bool showNoneBoot = hasLeftFoot || hasRightFoot;
                return "Place boot on (L)eft Foot or (R)ight Foot?" + (showNoneBoot ? none : "");
            case Pickup.PickupType.Compass:
                bool showNoneCompass = hasLeftHand || hasRightHand;
                return "Place compass in (L)eft Hand or (R)ight Hand?" + (showNoneCompass ? none : "");
            case Pickup.PickupType.Headband:
                return "Place headband on (H)ead?" + (hasHead ? none : "");
            case Pickup.PickupType.Wristband:
                bool showNoneWristband = hasLeftHand || hasRightHand;
                return "Place wristband on (L)eft Hand or (R)ight Hand?" + (showNoneWristband ? none : "");
            case Pickup.PickupType.BlueCape:
                return "Place blue cape on (B)ack?" + (hasBack ? none : "");
            default:
                return "";
        }
    }

    void Update()
    {
        UpdateCompassArrow();
        if (!awaitingPlacementInput || pendingPickup == null) return;
        var p = pendingPickup.GetComponent<Pickup>();
        if (p == null) return;
        Sprite sprite = null;
        var sr = pendingPickup.GetComponent<SpriteRenderer>();
        if (sr != null) sprite = sr.sprite;

        bool place = false;
        if (Input.GetKeyDown(KeyCode.N))
        {
            if (ShowNoneOption(p.pickupType))
            {
                ClearPlacementPrompt();
                return;
            }
        }
        else if (Input.GetKeyDown(KeyCode.B))
        {
            if ((p.pickupType == Pickup.PickupType.Shield || p.pickupType == Pickup.PickupType.GoldShield || p.pickupType == Pickup.PickupType.Cape || p.pickupType == Pickup.PickupType.BlueCape) && backImage != null)
            {
                PlaceInSlot(backImage, ref hasBack, sprite);
                equippedBack = p.pickupType;
                if (p.pickupType == Pickup.PickupType.Shield) backShieldDurability = 3;
                else if (p.pickupType == Pickup.PickupType.GoldShield) backShieldDurability = 5;
                if (playerController != null) playerController.EquipBack(p.pickupType);
                UpdateMoveControlsPosition();
                place = true;
            }
        }
        else if (Input.GetKeyDown(KeyCode.L))
        {
            if (p.pickupType == Pickup.PickupType.Shield || p.pickupType == Pickup.PickupType.GoldShield || p.pickupType == Pickup.PickupType.Spear || p.pickupType == Pickup.PickupType.GoldSpear || p.pickupType == Pickup.PickupType.Compass || p.pickupType == Pickup.PickupType.Wristband)
            {
                if (leftHandImage != null) { PlaceInSlot(leftHandImage, ref hasLeftHand, sprite); equippedLeftHand = p.pickupType; if (p.pickupType == Pickup.PickupType.Shield) leftHandShieldDurability = 3; else if (p.pickupType == Pickup.PickupType.GoldShield) leftHandShieldDurability = 5; if (playerController != null) playerController.EquipLeftHand(p.pickupType); place = true; }
            }
            else if (p.pickupType == Pickup.PickupType.Boot || p.pickupType == Pickup.PickupType.GoldBoot)
            {
                if (leftFootImage != null) { PlaceInSlot(leftFootImage, ref hasLeftFoot, sprite); equippedLeftFoot = p.pickupType; if (playerController != null) playerController.EquipLeftFoot(p.pickupType); place = true; }
            }
        }
        else if (Input.GetKeyDown(KeyCode.R))
        {
            if (p.pickupType == Pickup.PickupType.Shield || p.pickupType == Pickup.PickupType.GoldShield || p.pickupType == Pickup.PickupType.Spear || p.pickupType == Pickup.PickupType.GoldSpear || p.pickupType == Pickup.PickupType.Compass || p.pickupType == Pickup.PickupType.Wristband)
            {
                if (rightHandImage != null) { PlaceInSlot(rightHandImage, ref hasRightHand, sprite); equippedRightHand = p.pickupType; if (p.pickupType == Pickup.PickupType.Shield) rightHandShieldDurability = 3; else if (p.pickupType == Pickup.PickupType.GoldShield) rightHandShieldDurability = 5; if (playerController != null) playerController.EquipRightHand(p.pickupType); place = true; }
            }
            else if (p.pickupType == Pickup.PickupType.Boot || p.pickupType == Pickup.PickupType.GoldBoot)
            {
                if (rightFootImage != null) { PlaceInSlot(rightFootImage, ref hasRightFoot, sprite); equippedRightFoot = p.pickupType; if (playerController != null) playerController.EquipRightFoot(p.pickupType); place = true; }
            }
        }
        else if (Input.GetKeyDown(KeyCode.H))
        {
            if ((p.pickupType == Pickup.PickupType.Helm || p.pickupType == Pickup.PickupType.GoldHelm || p.pickupType == Pickup.PickupType.Headband) && headImage != null)
            {
                int oldMax = GetEffectiveMaxHealth();
                int currentHealth = playerController != null ? playerController.health : oldMax;
                PlaceInSlot(headImage, ref hasHead, sprite);
                equippedHead = p.pickupType;
                if (p.pickupType == Pickup.PickupType.Helm || p.pickupType == Pickup.PickupType.GoldHelm)
                    ApplyHelmHealthChange(oldMax, currentHealth);
                if (playerController != null) playerController.EquipHead(p.pickupType);
                UpdateHealthDisplay();
                place = true;
            }
        }

        if (place)
        {
            ConsumePickup();
            ClearPlacementPrompt();
        }
    }

    bool ShowNoneOption(Pickup.PickupType type)
    {
        switch (type)
        {
            case Pickup.PickupType.Shield:
            case Pickup.PickupType.GoldShield:
                return hasBack || hasLeftHand || hasRightHand;
            case Pickup.PickupType.Spear:
            case Pickup.PickupType.GoldSpear:
                return hasLeftHand || hasRightHand;
            case Pickup.PickupType.Cape:
                return hasBack;
            case Pickup.PickupType.Helm:
            case Pickup.PickupType.GoldHelm:
                return hasHead;
            case Pickup.PickupType.Boot:
            case Pickup.PickupType.GoldBoot:
                return hasLeftFoot || hasRightFoot;
            case Pickup.PickupType.Compass:
            case Pickup.PickupType.Wristband:
                return hasLeftHand || hasRightHand;
            case Pickup.PickupType.Headband:
                return hasHead;
            case Pickup.PickupType.BlueCape:
                return hasBack;
            default:
                return false;
        }
    }

    void PlaceInSlot(Image slotImage, ref bool slotFlag, Sprite sprite)
    {
        if (slotImage != null && sprite != null)
        {
            slotImage.sprite = sprite;
            slotImage.enabled = true;
            slotImage.color = Color.white;
        }
        slotFlag = true;
    }

    void ConsumePickup(GameObject pickupToConsume = null)
    {
        GameObject toConsume = pickupToConsume != null ? pickupToConsume : pendingPickup;
        if (toConsume == null) return;
        spawnedPickups.Remove(toConsume);
        bool wasDockStarter = dockStarterPickups.Contains(toConsume);
        Destroy(toConsume);
        if (wasDockStarter)
        {
            foreach (var other in dockStarterPickups)
            {
                if (other != null)
                {
                    spawnedPickups.Remove(other);
                    Destroy(other);
                }
            }
            dockStarterPickups.Clear();
        }
        pendingPickup = null;
    }

    void ClearPlacementPrompt()
    {
        awaitingPlacementInput = false;
        pendingPickup = null;
        pickupText.text = "";
        pickupTextBackground.SetActive(false);
    }

    void SpawnSoldier(Vector2Int cell, Vector2Int facing, float rotationZ, int spriteIndex)
    {
        Vector2 world = CellToWorld(cell);
        var go = Instantiate(soldierPrefab, new Vector3(world.x, world.y, 0f), Quaternion.Euler(0, 0, rotationZ));
        spawnedSoldiers.Add(go);
        var soldier = go.GetComponent<Soldier>();
        soldier.facingDirection = facing;
        soldier.gameController = this;
        soldier.GetComponent<SpriteRenderer>().sprite = soldierSprites[spriteIndex];
        soldier.FireProjectile();
    }

    void PickNewObjective()
    {
        audioSource.PlayOneShot(messageDeliveredSound);
        if (currentMessageTarget != null)
            currentMessageTarget.SetAsMessageTarget(false);
        currentMessageTarget = null;

        var alive = new List<Soldier>();
        foreach (var go in spawnedSoldiers)
        {
            if (go == null) continue;
            var s = go.GetComponent<Soldier>();
            if (s != null) alive.Add(s);
        }
        if (alive.Count == 0) return;

        currentMessageTarget = alive[Random.Range(0, alive.Count)];
        currentMessageTarget.SetAsMessageTarget(true);

        string name = SoldierNames[Random.Range(0, SoldierNames.Length)];
        Vector2Int targetCell = WorldToCell(currentMessageTarget.transform.position);
        string quadrant = GetQuadrantDescription(targetCell);
        if (instructionsText != null)
            instructionsText.text = $"Deliver a message to {name} in the {quadrant} of the battlefield.";
    }

    string GetQuadrantDescription(Vector2Int cell)
    {
        int centerX = gridWidth / 2;
        int centerY = GridHeight / 2;
        bool left = cell.x < centerX;
        bool right = cell.x > centerX;
        bool lower = cell.y < centerY;
        bool upper = cell.y > centerY;
        if (upper && left) return "north-west";
        if (upper && right) return "north-east";
        if (lower && left) return "south-west";
        if (lower && right) return "south-east";
        if (left) return "west";
        if (right) return "east";
        if (upper) return "north";
        if (lower) return "south";
        return "center";
    }

    public void CheckMessageDelivered()
    {
        if (currentMessageTarget == null || currentMessageTarget.gameObject == null) return;
        if (playerController == null) return;

        Vector2Int playerCell = WorldToCell(playerController.transform.position);
        Vector2Int targetCell = WorldToCell(currentMessageTarget.transform.position);
        int dx = Mathf.Abs(playerCell.x - targetCell.x);
        int dy = Mathf.Abs(playerCell.y - targetCell.y);
        if (dx + dy != 1) return;
        messagesDeliveredCount++;
        messagesDeliveredText.text = $"Msgs Delivered: {messagesDeliveredCount}";
        PickNewObjective();
    }

    public void PlayerMoved()
    {
        projectilesMovingCount = projectiles.Count;
        projectilesFinishedCount = 0;
        foreach (var p in projectiles)
            p.TurnPassed();
        foreach (var s in spawnedSoldiers)
        {
            if (s != null)
                s.GetComponent<Soldier>().TurnPassed();
        }
    }

    bool damagedFromHunger = false;
    public void PlayerStepped()
    {
        if (playerController != null && !gameOver)
        {
            hunger = Mathf.Min(HungerMax, hunger + 1);
            if (hunger >= HungerMax)
            {
                stepsWhileStarving++;
                if (stepsWhileStarving % 3 == 0)
                {
                    damagedFromHunger = true;
                    Debug.Log("damaged from hunger: " + damagedFromHunger);
                    playerController.TakeDamage();
                }
            }
            else
                stepsWhileStarving = 0;
            UpdateHungerDisplay();
        }
        if (stepsRemainingText != null)
            stepsRemainingText.text = $"Steps: {playerController.movesRemaining}/{GetEffectiveMovesPerTurn()}";
        Invoke("UpdateMoveControlsPosition", 0.3f);
    }

    void UpdateHungerDisplay()
    {
        if (hungerText != null)
            hungerText.text = $"Hunger: {hunger}/{HungerMax}";
    }

    public bool IsDiagonalMoveAllowed()
    {
        return equippedBack == Pickup.PickupType.Cape;
    }

    bool HasCompass()
    {
        return equippedLeftHand == Pickup.PickupType.Compass || equippedRightHand == Pickup.PickupType.Compass;
    }

    void UpdateCompassArrow()
    {
        if (compassArrow == null) return;
        bool show = HasCompass();
        compassArrow.gameObject.SetActive(show);
        if (!show) return;
        if (playerController == null || currentMessageTarget == null || currentMessageTarget.gameObject == null)
            return;
        Vector2 playerPos = playerController.transform.position;
        Vector2 targetPos = currentMessageTarget.transform.position;
        Vector2 dir = (targetPos - playerPos).normalized;
        if (dir.sqrMagnitude < 0.001f) return;
        float angle = Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg;
        compassArrow.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public int GetSpearDamage()
    {
        int damage = 0;
        if (equippedLeftHand == Pickup.PickupType.Spear) damage += 1;
        if (equippedLeftHand == Pickup.PickupType.GoldSpear) damage += 2;
        if (equippedRightHand == Pickup.PickupType.Spear) damage += 1;
        if (equippedRightHand == Pickup.PickupType.GoldSpear) damage += 2;
        return damage;
    }

    public (bool attacked, bool soldierDied) TryPlayerAttackSoldier(Vector2Int cell)
    {
        Soldier s = GetSoldierAtCell(cell);
        if (s == null) return (false, false);
        int damage = GetSpearDamage();
        Debug.Log($"[GameController] TryPlayerAttackSoldier: spear damage={damage}, soldier health before={s.health}");
        if (damage <= 0) return (false, false);
        bool died = s.TakeDamage(damage);
        return (true, died);
    }

    void UpdateMoveControlsPosition()
    {
        if (moveControls != null) moveControls.position = playerController.transform.position;
        if (diagonalMoveControls != null)
        {
            diagonalMoveControls.position = playerController.transform.position;
            diagonalMoveControls.gameObject.SetActive(IsDiagonalMoveAllowed());
        }
    }

    public void ProjectileFinishedMove(Projectile projectile)
    {
        projectilesFinishedCount++;
        if (IsOutOfBounds(projectile.cellPosition))
        {
            ProjectileHit(projectile);
        }
        if (projectilesFinishedCount >= projectilesMovingCount)
            ResolveCellCollisions();
    }

    bool IsOutOfBounds(Vector2Int cell)
    {
        return cell.x < 0 || cell.x >= gridWidth || cell.y < 0 || cell.y >= GridHeight;
    }

    Vector2Int GetPlayerFacing()
    {
        if (playerController == null) return Vector2Int.up;
        float z = playerController.transform.eulerAngles.z;
        if (z >= 315f || z < 45f) return new Vector2Int(0, 1);
        if (z >= 45f && z < 135f) return new Vector2Int(-1, 0);
        if (z >= 135f && z < 225f) return new Vector2Int(0, -1);
        return new Vector2Int(1, 0);
    }

    bool TryBlockWithShield(Projectile p)
    {
        Vector2Int hitDir = p.moveDirection;
        Vector2Int facing = GetPlayerFacing();
        Vector2Int fromBehind = facing;
        Vector2Int fromRight = new Vector2Int(-facing.y, facing.x);
        Vector2Int fromLeft = new Vector2Int(facing.y, -facing.x);

        if (backShieldDurability.HasValue && hitDir == fromBehind)
        {
            backShieldDurability = backShieldDurability.Value - 1;
            if (backShieldDurability.Value <= 0)
            {
                backShieldDurability = null;
                hasBack = false;
                equippedBack = null;
                if (backImage != null) { backImage.sprite = null; backImage.enabled = false; }
                if (playerController != null) playerController.UnequipShieldFromBack();
                if (instructionsText != null) instructionsText.text = "Oh no! Your shield broke!";
            }
            return true;
        }
        if (leftHandShieldDurability.HasValue && hitDir == fromLeft)
        {
            leftHandShieldDurability = leftHandShieldDurability.Value - 1;
            if (leftHandShieldDurability.Value <= 0)
            {
                leftHandShieldDurability = null;
                hasLeftHand = false;
                equippedLeftHand = null;
                if (leftHandImage != null) { leftHandImage.sprite = null; leftHandImage.enabled = false; }
                if (playerController != null) playerController.UnequipShieldFromLeftHand();
                if (instructionsText != null) instructionsText.text = "Oh no! Your shield broke!";
            }
            return true;
        }
        if (rightHandShieldDurability.HasValue && hitDir == fromRight)
        {
            rightHandShieldDurability = rightHandShieldDurability.Value - 1;
            if (rightHandShieldDurability.Value <= 0)
            {
                rightHandShieldDurability = null;
                hasRightHand = false;
                equippedRightHand = null;
                if (rightHandImage != null) { rightHandImage.sprite = null; rightHandImage.enabled = false; }
                if (playerController != null) playerController.UnequipShieldFromRightHand();
                if (instructionsText != null) instructionsText.text = "Oh no! Your shield broke!";
            }
            return true;
        }
        return false;
    }

    void ResolveCellCollisions()
    {
        var toDestroy = new HashSet<Projectile>();
        var soldiersToDamage = new HashSet<Soldier>();
        Vector2Int playerCell = playerController != null ? WorldToCell(playerController.transform.position) : new Vector2Int(int.MinValue, int.MinValue);

        for (int i = 0; i < projectiles.Count; i++)
        {
            Projectile p = projectiles[i];
            if (p == null) continue;

            Vector2Int cell = p.cellPosition;

            Soldier soldierAtCell = GetSoldierAtCell(cell);
            if (soldierAtCell != null)
            {
                soldiersToDamage.Add(soldierAtCell);
                toDestroy.Add(p);
            }

            if (playerController != null)
            {
                bool playerHit = (cell == playerCell) ||
                    (p.fromCell == playerCell && p.cellPosition == playerFromCell) || (p.fromCell == playerFromCell && p.cellPosition == playerCell);
                if (playerHit)
                {
                    if (TryBlockWithShield(p))
                        toDestroy.Add(p);
                    else
                    {
                        damagedFromHunger = false;
                        Debug.Log("damaged from hunger: " + damagedFromHunger);
                        playerController.TakeDamage();
                        toDestroy.Add(p);
                    }
                }
            }

            for (int j = i + 1; j < projectiles.Count; j++)
            {
                Projectile q = projectiles[j];
                if (q == null) continue;

                if (q.cellPosition == cell)
                {
                    toDestroy.Add(p);
                    toDestroy.Add(q);
                }
                else if (p.fromCell == q.cellPosition && q.fromCell == p.cellPosition)
                {
                    toDestroy.Add(p);
                    toDestroy.Add(q);
                }
            }
        }

        foreach (var s in soldiersToDamage)
            if (s != null) s.TakeDamage();
        foreach (var p in toDestroy)
            if (p != null) ProjectileHit(p);

        if (playerController != null)
            playerFromCell = WorldToCell(playerController.transform.position);
    }

    Soldier GetSoldierAtCell(Vector2Int cell)
    {
        foreach (var go in spawnedSoldiers)
        {
            if (go == null) continue;
            Vector2Int c = WorldToCell(go.transform.position);
            if (c == cell) return go.GetComponent<Soldier>();
        }
        return null;
    }

    public void SoldierDestroyed(Soldier soldier)
    {
        if (currentMessageTarget == soldier)
            PickNewObjective();
        Vector2Int cell = WorldToCell(soldier.transform.position);
        spawnedSoldiers.Remove(soldier.gameObject);
        Destroy(soldier.gameObject, 0.1f);
        if (!gameOver && initialSoldierCount > 0 && spawnedSoldiers.Count <= initialSoldierCount / 2)
        {
            GameOver("Too many have died in this pointless battle");
            return;
        }
        if (Random.value < 0.25f)
        {
            bool dropFish = fishPrefab != null && Random.value < 0.3f;
            if (dropFish && fishPrefab != null)
                SpawnPickupWithPrefab(cell, fishPrefab);
            else if (commonPickupPrefabs != null && commonPickupPrefabs.Length > 0 || rarePickupPrefabs != null && rarePickupPrefabs.Length > 0)
                SpawnPickupAtCell(cell, Random.value < 0.2f);
            else if (fishPrefab != null)
                SpawnPickupWithPrefab(cell, fishPrefab);
        }
    }

    public void ProjectileHit(Projectile projectile)
    {
        projectiles.Remove(projectile);
        Destroy(projectile.gameObject, 0.1f);
    }

    public void PlayerDestroyed(PlayerController player)
    {
        if (damagedFromHunger)
        {
            string message = "You starved to death, maybe the next messenger will eat more fish.";
            GameOver(message);
        }
        else 
        {
            GameOver();
        }
    }

    public bool gameOver = false;
    void GameOver(string instructionsMessage = null)
    {
        audioSource.PlayOneShot(gameOverSound);
        gameOver = true;
        gameOverScreen.SetActive(true);
        messagesDeliveredText.text = $"Msgs Delivered: {messagesDeliveredCount}";
        instructionsText.text = instructionsMessage != null ? instructionsMessage : "You died, maybe the next messenger won't get shot.";
        pickupText.text = "";
        pickupTextBackground.SetActive(false);
    }

    public void PlayAgain()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
