using UnityEngine;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    public int movesPerTurn = 1;
    public GameController gameController;
    public int health = 3;
    float moveDuration = 0.15f;

    int movesRemaining = 0;
    bool isMoving;
    float holdRepeatDelay = 0.5f;
    float repeadMovementInterval = 0.3f;
    Vector3 holdMove;
    float holdRotation;
    float holdRepeatReadyTime = -1f;

    void Start()
    {
        Vector2 startPos = gameController.DockCenterWorld;
        transform.position = new Vector3(startPos.x, startPos.y, transform.position.z);
    }

    void Update()
    {
        if (isMoving) return;

        bool up = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        bool down = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);

        if (!up && !down && !left && !right)
        {
            holdRepeatReadyTime = -1f;
            return;
        }

        Vector3 move = Vector3.zero;
        float rotation = 0f;
        if (up) { move = new Vector3(0, 1, 0); rotation = 0f; }
        else if (down) { move = new Vector3(0, -1, 0); rotation = 180f; }
        else if (left) { move = new Vector3(-1, 0, 0); rotation = 90f; }
        else if (right) { move = new Vector3(1, 0, 0); rotation = 270f; }

        if (move == Vector3.zero) return;

        bool justPressed = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) ||
            Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) ||
            Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) ||
            Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);

        if (justPressed || (holdMove == move && Time.time >= holdRepeatReadyTime))
        {
            if (TryMove(move, rotation))
            {
                holdMove = move;
                holdRotation = rotation;
                holdRepeatReadyTime = Time.time + holdRepeatDelay;
                if (!justPressed)
                {
                    holdRepeatReadyTime = Time.time + repeadMovementInterval;
                }
            }
            else
            {
                holdRepeatReadyTime = -1f;
            }
        }
    }

    bool TryMove(Vector3 move, float rotation)
    {
        if (gameController.AwaitingPlacementInput())
            return false;
        Vector3 target = transform.position + move;
        Vector2Int cell = gameController.WorldToCell(target);
        if (!gameController.IsValidCell(cell.x, cell.y))
            return false;
        if (gameController.HasSoldierAtCell(cell.x, cell.y))
            return false;
        if (gameController.HasRockAtCell(cell.x, cell.y))
            return false;

        transform.rotation = Quaternion.Euler(0, 0, rotation);
        StartCoroutine(MoveToCoroutine(target));
        return true;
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
        gameController.CheckMessageDelivered();
        gameController.CheckPickupCollected();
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
        GetComponent<SpriteRenderer>().color = Color.red;
        Invoke("ResetColor", 0.3f);
        gameController.healthText.text = $"Health: {health}";
        if (health <= 0)
            gameController.PlayerDestroyed(this);
    }

    void ResetColor()
    {
        GetComponent<SpriteRenderer>().color = Color.white;
    }
}
