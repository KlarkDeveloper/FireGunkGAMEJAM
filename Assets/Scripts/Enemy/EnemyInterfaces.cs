using UnityEngine;

public interface IEnemyStats
{
    void ApplyScaling(int healthMultiplier, int healthBonus, int damageMultiplier, int damageBonus);
}

public interface IHitReceiver
{
    void TakeDamage(int damage, Vector3 hitPoint, bool isHeadshot);
}
