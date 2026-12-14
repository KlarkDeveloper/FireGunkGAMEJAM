using UnityEngine;

[DisallowMultipleComponent]
public class EnemySpawnTracker : MonoBehaviour
{
    public int TypeIndex { get; private set; }

    private EnemySpawner owner;

    public void Setup(EnemySpawner spawner, int typeIndex)
    {
        owner = spawner;
        TypeIndex = typeIndex;
    }

    private void OnDestroy()
    {
        if (owner != null)
            owner.Unregister(this);
    }
}
