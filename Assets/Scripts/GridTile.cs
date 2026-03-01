using UnityEngine;

public class GridTile : MonoBehaviour
{

    public SpriteRenderer baseSprite;
    public SpriteRenderer secondSprite;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void SetBaseSprite(Sprite sprite)
    {
        baseSprite.sprite = sprite;
    }

    public void SetSecondSprite(Sprite sprite)
    {
        secondSprite.sprite = sprite;
    }
}
