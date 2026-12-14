using System.Collections;
using System.Collections.Generic;
using UnityEngine;


public class PlayerInventory : MonoBehaviour //inventario para las armas y cambiar todo eso, probablemente sea una basura este codigo jaja.
{
    [Header("Referencias")]
    public PlayerController playerController;
    public EnemySpawner enemySpawner;
    public PlayerXP playerXP;

    [Header("Variables modificables en el juego")]
    //PLAYER PASIVE STATS
    public int MAX_HP = 100;
    public int HP_REGEN = 1;
    public int SHIELD = 0;
    public int LIFE_STEAL = 0; // % esta tendria que ser un porcentaje de la vida que robas a un enemigo

    //PLAYER AGRESSIVE STATS
    public float DAMAGE_MULTIPLIER = 1; //el multiplicado, inicia con 1
    public int CRIT_CHANCE = 1; // % ESTE ES EL PORCENTAJE
    public float CRIT_DAMAGE = 2; // X Multiplicador de el daño critico conforme al daño base
    public int PROJECTILE_COUNT = 1; //cantidad de projectiles capaces de tirar el jugador
    public int PROJECTILE_BOUNCES = 0; //CANTIDAD DE REBOTES
    public int PROJECTILE_SPEED = 100; //Velocidad total, es un %

    public int EXTRA_JUMPS;
    public float MOVE_SPEED; //NUEVO: velocidad de movimiento. Se copia sola de PlayerMovement.speed al iniciar (el valor del inspector se ignora)
    private bool moveSpeedInitialized;

    public int ATTACK_SPEED = 100; //velocidad de ataque
    public int RELOAD_SPEED = 100; //velocidad de recarga
    public int WEAPON_RANGE = 100; //alcance
    public int KNOCKBACK = 100;    //empuje a enemigos

    public int WEAPON_DAMAGE = 0;      //% de dano extra
    public int WEAPON_CRIT_CHANCE = 0; //puntos de % de probabilidad de critico
    public int WEAPON_CRIT_DAMAGE = 0; //puntos de % extra al multiplicador critico
    public int LUCK = 0; //%  (OJO: nada lo lee todavia, ver Update)
    public int DIFFICULTY = 0; //%, INICIA EN 0

    public float PICKUP_RANGE; //CAPACIDAD PARA AGARRAR LAS ORBES O LAS MONEDAS
    public float XP_GAIN; //MULTIPLICADOR DE GANANCIA, LIMITADO A 10
    public float GOLD_GAIN; //MULTIPLICADOR DE GANANCIA, LIMITADO A 99

    public void Update()
    {
        playerController.Health.defaultMaxHealth = MAX_HP;
        playerController.Health.regenerationAmount = HP_REGEN;
        playerController.Health.MaxShield = SHIELD;
        playerController.Health.lifeStealPercent = LIFE_STEAL;

        playerController.Weapon.damageMultiplier = DAMAGE_MULTIPLIER;
        playerController.Weapon.critChance = CRIT_CHANCE;
        playerController.Weapon.critDamage = CRIT_DAMAGE;
        playerController.Weapon.PROJECTILE_COUNT = PROJECTILE_COUNT;
        playerController.Weapon.PROJECTILE_BOUNCES = PROJECTILE_BOUNCES;
        playerController.Weapon.PROJECTILE_SPEED = PROJECTILE_SPEED;
        playerController.Weapon.attackSpeedPercent = ATTACK_SPEED;
        playerController.Weapon.reloadSpeedPercent = RELOAD_SPEED;
        playerController.Weapon.rangePercent = WEAPON_RANGE;
        playerController.Weapon.knockbackPercent = KNOCKBACK;
        playerController.Weapon.weaponDamageBonus = WEAPON_DAMAGE; 
        playerController.Weapon.weaponCritChanceBonus = WEAPON_CRIT_CHANCE;
        playerController.Weapon.weaponCritDamageBonus = WEAPON_CRIT_DAMAGE;

        playerController.Movement.extraJumps = EXTRA_JUMPS;
        if (!moveSpeedInitialized)
        {
            MOVE_SPEED = playerController.Movement.speed; 
            moveSpeedInitialized = true;
        }
        playerController.Movement.speed = MOVE_SPEED;
        //Suerte
        enemySpawner.Difficulty = DIFFICULTY;

        playerXP.pickRange = PICKUP_RANGE;
        playerXP.XP_Gain = XP_GAIN;
        playerXP.Gold_Gain = GOLD_GAIN;

    }

    public float GetStat(PlayerStat stat)
    {
        switch (stat)
        {
            case PlayerStat.MaxHp: return MAX_HP;
            case PlayerStat.HpRegen: return HP_REGEN;
            case PlayerStat.Shield: return SHIELD;
            case PlayerStat.LifeSteal: return LIFE_STEAL;
            case PlayerStat.DamageMultiplier: return DAMAGE_MULTIPLIER;
            case PlayerStat.CritChance: return CRIT_CHANCE;
            case PlayerStat.CritDamage: return CRIT_DAMAGE;
            case PlayerStat.ProjectileCount: return PROJECTILE_COUNT;
            case PlayerStat.ProjectileBounces: return PROJECTILE_BOUNCES;
            case PlayerStat.ProjectileSpeed: return PROJECTILE_SPEED;
            case PlayerStat.ExtraJumps: return EXTRA_JUMPS;
            case PlayerStat.MoveSpeed: return MOVE_SPEED;
            case PlayerStat.Luck: return LUCK;
            case PlayerStat.Difficulty: return DIFFICULTY;
            case PlayerStat.PickupRange: return PICKUP_RANGE;
            case PlayerStat.XpGain: return XP_GAIN;
            case PlayerStat.GoldGain: return GOLD_GAIN;
            case PlayerStat.AttackSpeed: return ATTACK_SPEED;
            case PlayerStat.ReloadSpeed: return RELOAD_SPEED;
            case PlayerStat.WeaponRange: return WEAPON_RANGE;
            case PlayerStat.Knockback: return KNOCKBACK;
            case PlayerStat.WeaponDamage: return WEAPON_DAMAGE;
            case PlayerStat.WeaponCritChance: return WEAPON_CRIT_CHANCE;
            case PlayerStat.WeaponCritDamage: return WEAPON_CRIT_DAMAGE;
            default: return 0f;
        }
    }

    public void SetStat(PlayerStat stat, float value)
    {
        AddStat(stat, value - GetStat(stat));
    }

    public void AddStat(PlayerStat stat, float amount)
    {
        int whole = Mathf.RoundToInt(amount); //para los campos int

        switch (stat)
        {
            case PlayerStat.MaxHp: MAX_HP += whole; break;
            case PlayerStat.HpRegen: HP_REGEN += whole; break;
            case PlayerStat.Shield: SHIELD += whole; break;
            case PlayerStat.LifeSteal: LIFE_STEAL += whole; break;
            case PlayerStat.DamageMultiplier: DAMAGE_MULTIPLIER += amount; break;
            case PlayerStat.CritChance: CRIT_CHANCE += whole; break;
            case PlayerStat.CritDamage: CRIT_DAMAGE += amount; break;
            case PlayerStat.ProjectileCount: PROJECTILE_COUNT += whole; break;
            case PlayerStat.ProjectileBounces: PROJECTILE_BOUNCES += whole; break;
            case PlayerStat.ProjectileSpeed: PROJECTILE_SPEED += whole; break;
            case PlayerStat.ExtraJumps: EXTRA_JUMPS += whole; break;
            case PlayerStat.MoveSpeed: MOVE_SPEED += amount; break;
            case PlayerStat.Luck: LUCK += whole; break;
            case PlayerStat.Difficulty: DIFFICULTY += whole; break;
            case PlayerStat.PickupRange: PICKUP_RANGE += amount; break;
            case PlayerStat.XpGain: XP_GAIN += amount; break;
            case PlayerStat.GoldGain: GOLD_GAIN += amount; break;
            case PlayerStat.AttackSpeed: ATTACK_SPEED += whole; break;
            case PlayerStat.ReloadSpeed: RELOAD_SPEED += whole; break;
            case PlayerStat.WeaponRange: WEAPON_RANGE += whole; break;
            case PlayerStat.Knockback: KNOCKBACK += whole; break;
            case PlayerStat.WeaponDamage: WEAPON_DAMAGE += whole; break;
            case PlayerStat.WeaponCritChance: WEAPON_CRIT_CHANCE += whole; break;
            case PlayerStat.WeaponCritDamage: WEAPON_CRIT_DAMAGE += whole; break;
        }
    }
}
