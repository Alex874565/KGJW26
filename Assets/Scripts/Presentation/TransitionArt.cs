using UnityEngine;

[CreateAssetMenu(menuName = "Carol/Transition Art", fileName = "TransitionArt")]
public class TransitionArt : ScriptableObject
{
    const string ResourcePath = "Carol/TransitionArt";

    static TransitionArt cached;

    [Tooltip("Pool for inter-scene loading curtains. One is picked at random each fade.")]
    public Sprite[] cutscenes;

    public static TransitionArt Current
    {
        get
        {
            if (cached == null)
            {
                cached = Resources.Load<TransitionArt>(ResourcePath);
            }

            return cached;
        }
    }
}
