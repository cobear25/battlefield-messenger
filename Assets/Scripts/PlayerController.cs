using UnityEngine;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    public int movesPerTurn = 2;
    public GameController gameController;
    public int health = 3;
    float moveDuration = 0.15f;

    int movesRemaining = 0;
    bool isMoving;

    void Start()
    {
        Vector2 startPos = gameController.DockCenterWorld;
        transform.position = new Vector3(startPos.x, startPos.y, transform.position.z);
    }

    void Update()
    {
        if (isMoving) return;

        Vector3 move = Vector3.zero;
        float rotation = 0f;

        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
        {
            move = new Vector3(0, 1, 0);
            rotation = 0f;
        }
        else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
        {
            move = new Vector3(0, -1, 0);
            rotation = 180f;
        }
        else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
        {
            move = new Vector3(-1, 0, 0);
            rotation = 90f;
        }
        else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
        {
            move = new Vector3(1, 0, 0);
            rotation = 270f;
        }

        if (move != Vector3.zero)
            TryMove(move, rotation);
    }

    void TryMove(Vector3 move, float rotation)
    {
        Vector3 target = transform.position + move;
        Vector2Int cell = gameController.WorldToCell(target);
        if (!gameController.IsValidCell(cell.x, cell.y))
            return;
        if (gameController.HasSoldierAtCell(cell.x, cell.y))
            return;

        transform.rotation = Quaternion.Euler(0, 0, rotation);
        StartCoroutine(MoveToCoroutine(target));
    }

    IEnumerator MoveToCoroutine(Vector3 target)
    {
        Moved();
        isMoving = true;
        Vector3 start = transform.position;
        float z = start.z;

        for (float t = 0; t < moveDuration; t += Time.deltaTime)
        {
            float n = Mathf.Clamp01(t / moveDuration);
            transform.position = new Vector3(
                Mathf.Lerp(start.x, target.x, n),
                Mathf.Lerp(start.y, target.y, n),
                z
            );
            yield return null;
        }

        transform.position = new Vector3(target.x, target.y, z);
        isMoving = false;
    }

    void Moved()
    {
        movesRemaining--;
        if (movesRemaining <= 0)
        {
            gameController.PlayerMoved();
            movesRemaining = movesPerTurn;
        }
    }

    public void TakeDamage()
    {
        health--;
        if (health <= 0)
            gameController.PlayerDestroyed(this);
    }
}
