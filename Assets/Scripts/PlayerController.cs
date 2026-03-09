using UnityEngine;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    public int movesPerTurn = 1;
    public GameController gameController;
    public int baseMaxHealth = 3;
    public int health = 3;
    float moveDuration = 0.15f;
    public GameObject rightShield;
    public GameObject leftShield;
    public GameObject backShield;
    public GameObject rightGoldShield;
    public GameObject leftGoldShield;
    public GameObject backGoldShield;
    public GameObject rightSpear;
    public GameObject leftSpear;
    public GameObject rightGoldSpear;
    public GameObject leftGoldSpear;
    public GameObject cape;
    public GameObject blueCape;
    public AudioSource audioSource;
    public AudioClip hitSound;

    public int movesRemaining = 0;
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
        bool diagonalAllowed = gameController.IsDiagonalMoveAllowed();
        bool q = diagonalAllowed && Input.GetKey(KeyCode.Q);
        bool e = diagonalAllowed && Input.GetKey(KeyCode.E);
        bool z = diagonalAllowed && Input.GetKey(KeyCode.Z);
        bool x = diagonalAllowed && Input.GetKey(KeyCode.X);

        if (!up && !down && !left && !right && !q && !e && !z && !x)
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
        else if (q) { move = new Vector3(-1, 1, 0); rotation = 0f; }
        else if (e) { move = new Vector3(1, 1, 0); rotation = 0f; }
        else if (z) { move = new Vector3(-1, -1, 0); rotation = 180f; }
        else if (x) { move = new Vector3(1, -1, 0); rotation = 180f; }

        if (move == Vector3.zero) return;

        bool justPressed = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) ||
            Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) ||
            Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) ||
            Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) ||
            (diagonalAllowed && (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.X)));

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
        if (gameController.gameOver)
            return false;
        if (gameController.AwaitingPlacementInput())
            return false;
        Vector3 target = transform.position + move;
        Vector2Int cell = gameController.WorldToCell(target);
        if (!gameController.IsValidCell(cell.x, cell.y))
            return false;
        if (gameController.HasSoldierAtCell(cell.x, cell.y))
        {
            var (attacked, soldierDied) = gameController.TryPlayerAttackSoldier(cell);
            if (!attacked)
                return false;
            if (!soldierDied)
            {
                Moved();
                gameController.PlayerStepped();
                return true;
            }
        }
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
            movesRemaining = gameController.GetEffectiveMovesPerTurn();
        }
        gameController.PlayerStepped();
    }

    public void TakeDamage()
    {
        audioSource.PlayOneShot(hitSound);
        health--;
        GetComponent<SpriteRenderer>().color = Color.red;
        Invoke("ResetColor", 0.3f);
        gameController.UpdateHealthDisplay();
        if (health <= 0)
            gameController.PlayerDestroyed(this);
    }

    void ResetColor()
    {
        GetComponent<SpriteRenderer>().color = Color.white;
    }

    public void EquipBack(Pickup.PickupType type)
    {
        if (cape != null) cape.SetActive(false);
        if (blueCape != null) blueCape.SetActive(false);
        if (backShield != null) backShield.SetActive(false);
        if (backGoldShield != null) backGoldShield.SetActive(false);
        switch (type)
        {
            case Pickup.PickupType.Cape: if (cape != null) cape.SetActive(true); break;
            case Pickup.PickupType.BlueCape: if (blueCape != null) blueCape.SetActive(true); break;
            case Pickup.PickupType.Shield: if (backShield != null) backShield.SetActive(true); break;
            case Pickup.PickupType.GoldShield: if (backGoldShield != null) backGoldShield.SetActive(true); break;
        }
    }

    public void EquipHead(Pickup.PickupType type)
    {
    }

    public void EquipLeftHand(Pickup.PickupType type)
    {
        if (leftShield != null) leftShield.SetActive(false);
        if (leftGoldShield != null) leftGoldShield.SetActive(false);
        if (leftSpear != null) leftSpear.SetActive(false);
        if (leftGoldSpear != null) leftGoldSpear.SetActive(false);
        switch (type)
        {
            case Pickup.PickupType.Shield: if (leftShield != null) leftShield.SetActive(true); break;
            case Pickup.PickupType.GoldShield: if (leftGoldShield != null) leftGoldShield.SetActive(true); break;
            case Pickup.PickupType.Spear: if (leftSpear != null) leftSpear.SetActive(true); break;
            case Pickup.PickupType.GoldSpear: if (leftGoldSpear != null) leftGoldSpear.SetActive(true); break;
        }
    }

    public void EquipRightHand(Pickup.PickupType type)
    {
        if (rightShield != null) rightShield.SetActive(false);
        if (rightGoldShield != null) rightGoldShield.SetActive(false);
        if (rightSpear != null) rightSpear.SetActive(false);
        if (rightGoldSpear != null) rightGoldSpear.SetActive(false);
        switch (type)
        {
            case Pickup.PickupType.Shield: if (rightShield != null) rightShield.SetActive(true); break;
            case Pickup.PickupType.GoldShield: if (rightGoldShield != null) rightGoldShield.SetActive(true); break;
            case Pickup.PickupType.Spear: if (rightSpear != null) rightSpear.SetActive(true); break;
            case Pickup.PickupType.GoldSpear: if (rightGoldSpear != null) rightGoldSpear.SetActive(true); break;
        }
    }

    public void EquipLeftFoot(Pickup.PickupType type)
    {
    }

    public void EquipRightFoot(Pickup.PickupType type)
    {
    }

    public void UnequipShieldFromBack()
    {
        if (backShield != null) backShield.SetActive(false);
        if (backGoldShield != null) backGoldShield.SetActive(false);
    }

    public void UnequipShieldFromLeftHand()
    {
        if (leftShield != null) leftShield.SetActive(false);
        if (leftGoldShield != null) leftGoldShield.SetActive(false);
    }

    public void UnequipShieldFromRightHand()
    {
        if (rightShield != null) rightShield.SetActive(false);
        if (rightGoldShield != null) rightGoldShield.SetActive(false);
    }

    public void ResetEquipped()
    {
        if (rightShield != null) rightShield.SetActive(false);
        if (leftShield != null) leftShield.SetActive(false);
        if (backShield != null) backShield.SetActive(false);
        if (rightGoldShield != null) rightGoldShield.SetActive(false);
        if (leftGoldShield != null) leftGoldShield.SetActive(false);
        if (backGoldShield != null) backGoldShield.SetActive(false);
        if (rightSpear != null) rightSpear.SetActive(false);
        if (leftSpear != null) leftSpear.SetActive(false);
        if (rightGoldSpear != null) rightGoldSpear.SetActive(false);
        if (leftGoldSpear != null) leftGoldSpear.SetActive(false);
        if (cape != null) cape.SetActive(false);
        if (blueCape != null) blueCape.SetActive(false);
    }
}
