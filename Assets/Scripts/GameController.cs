using UnityEngine;
using System.Collections.Generic;

public class GameController : MonoBehaviour
{
    public Sprite sandSprite;
    public Sprite grassSprite;
    public Sprite woodSprite;
    public GameObject gridCellPrefab;
    public PlayerController playerController;
    public GameObject soldierPrefab;
    public Sprite[] soldierSprites;
    float cellSize = 1f;

    Color lightColor = Color.white;
    Color darkColor = new Color(0.95f, 0.95f, 0.95f);

    int gridWidth = 100;
    int mainIslandHeight = 100;

    float noiseScale = 0.08f;
    float islandFill = 0.5f;
    float peninsulaStrength = 0.4f;

    const int DockWidth = 3;
    const int DockHeightMin = 8;
    const int DockHeightMax = 12;

    int dockHeight;
    int GridHeight => mainIslandHeight;
    int DockStartY => 0;
    private Transform gridContainer;
    private bool[,] islandMask;
    private Vector2Int dockCenterCell;
    private List<GameObject> spawnedSoldiers = new List<GameObject>();
    public List<Projectile> projectiles = new List<Projectile>();
    int projectilesMovingCount;
    int projectilesFinishedCount;
    Vector2Int playerFromCell;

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
        foreach (var s in spawnedSoldiers)
            if (s != null) Destroy(s);
        spawnedSoldiers.Clear();

        islandMask = GenerateIslandMask();
        SpawnGrid();
        Vector2 start = DockCenterWorld;
        playerController.transform.position = new Vector3(start.x, start.y, playerController.transform.position.z);
        playerFromCell = WorldToCell(playerController.transform.position);
        AddSoldiers();
    }

    void AddSoldiers()
    {
        int soldiersToAdd = Random.Range(8, 15);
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
                if (cell == playerCell)
                {
                    playerController.TakeDamage();
                    toDestroy.Add(p);
                }
                else if ((p.fromCell == playerCell && p.cellPosition == playerFromCell) || (p.fromCell == playerFromCell && p.cellPosition == playerCell))
                {
                    playerController.TakeDamage();
                    toDestroy.Add(p);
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
        spawnedSoldiers.Remove(soldier.gameObject);
        Destroy(soldier.gameObject, 0.1f);
    }

    public void ProjectileHit(Projectile projectile)
    {
        projectiles.Remove(projectile);
        Destroy(projectile.gameObject, 0.1f);
    }

    public void PlayerDestroyed(PlayerController player)
    {
        Destroy(player.gameObject, 0.1f);
        GameOver();
    }

    void GameOver()
    {
        Debug.Log("Game Over");
    }
}
