using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public GameController gameController;

    void Start()
    {
        Vector2 startPos = gameController.DockCenterWorld;
        transform.position = new Vector3(startPos.x, startPos.y, transform.position.z);
    }

    void Update()
    {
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

        if (move != Vector3.zero && TryMove(move))
        {
            transform.rotation = Quaternion.Euler(0, 0, rotation);
            Moved();
        }
    }

    bool TryMove(Vector3 move)
    {
        Vector3 target = transform.position + move;
        Vector2Int cell = gameController.WorldToCell(target);
        if (!gameController.IsValidCell(cell.x, cell.y))
            return false;
        if (gameController.HasSoldierAtCell(cell.x, cell.y))
            return false;

        transform.position = target;
        return true;
    }

    void Moved()
    {
    }
}
