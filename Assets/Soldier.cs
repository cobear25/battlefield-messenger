using UnityEngine;

public class Soldier : MonoBehaviour
{
    public GameController gameController;
    public GameObject arrowPrefab;
    public GameObject fireBallPrefab;
    public Vector2Int facingDirection;
    public int health = 5;
    public GameObject messageDestinationIndicator;

    public bool facingRight => facingDirection.x > 0;

    public void SetAsMessageTarget(bool isTarget)
    {
        if (messageDestinationIndicator != null)
            messageDestinationIndicator.SetActive(isTarget);
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void TurnPassed()
    {
        Invoke("AttemptFireProjectile", 0.1f);
    }

    void AttemptFireProjectile()
    {
        if (Random.Range(0, 8) == 0)
        {
            FireProjectile();
        }
    }

    public void FireProjectile()
    {
        Vector2 newPos = (Vector2)transform.position + new Vector2(facingDirection.x, facingDirection.y);
        float angle = facingDirection.x > 0 ? 0f : facingDirection.x < 0 ? 180f : facingDirection.y > 0 ? 90f : 270f;
        Quaternion rotation = Quaternion.Euler(0, 0, angle);
        GameObject projectilePrefab = Random.Range(0, 2) == 0 ? fireBallPrefab : arrowPrefab;
        GameObject projectile = Instantiate(projectilePrefab, newPos, rotation);
        var proj = projectile.GetComponent<Projectile>();
        proj.moveDirection = facingDirection;
        proj.gameController = gameController;
        gameController.projectiles.Add(proj);
    }

    public bool TakeDamage(int amount = 1)
    {
        int healthBefore = health;
        health -= amount;
        Debug.Log($"[Soldier] TakeDamage: amount={amount}, health {healthBefore} -> {health}");
        GetComponent<SpriteRenderer>().color = Color.red;
        Invoke("ResetColor", 0.3f);
        if (health <= 0)
        {
            Debug.Log($"[Soldier] Died (health <= 0)");
            gameController.SoldierDestroyed(this);
            return true;
        }
        return false;
    }

    void ResetColor()
    {
        GetComponent<SpriteRenderer>().color = Color.white;
    }
}
