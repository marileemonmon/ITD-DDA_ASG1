using UnityEngine;

//plain old data object (PODO)
public class Player
{
    public string name;

    public string character;

    public Vector3 position;

    public Player()
    {
    }

    public Player(string name, string character, Vector3 position)
    {
        this.name = name;
        this.character = character;
        this.position = position;
    }
}
