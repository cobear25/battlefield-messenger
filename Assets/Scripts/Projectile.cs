using UnityEngine;
using System.Collections;

public class Projectile : MonoBehaviour
{
    public GameController gameController;
    public Vector2Int moveDirection;

    float moveDuration = 0.15f;

    public Vector2Int cellPosition { get; private set; }
    public Vector2Int fromCell { get; private set; }

    void Start()
    {
        float angle = moveDirection.x > 0 ? 0f : moveDirection.x < 0 ? 180f : moveDirection.y > 0 ? 90f : 270f;
        transform.rotation = Quaternion.Euler(0, 0, angle);
        if (gameController != null)
            cellPosition = gameController.WorldToCell(transform.position);
    }

    public void TurnPassed()
    {
        StartCoroutine(MoveNextCellCoroutine());
    }

    IEnumerator MoveNextCellCoroutine()
    {
        fromCell = cellPosition;
        cellPosition += moveDirection;

        Vector2 startWorld = gameController.CellToWorld(fromCell);
        Vector2 endWorld = gameController.CellToWorld(cellPosition);
        float z = transform.position.z;

        for (float t = 0; t < moveDuration; t += Time.deltaTime)
        {
            float n = Mathf.Clamp01(t / moveDuration);
            transform.position = new Vector3(
                Mathf.Lerp(startWorld.x, endWorld.x, n),
                Mathf.Lerp(startWorld.y, endWorld.y, n),
                z
            );
            yield return null;
        }

        transform.position = new Vector3(endWorld.x, endWorld.y, z);
        if (gameController != null)
            gameController.ProjectileFinishedMove(this);
    }
}