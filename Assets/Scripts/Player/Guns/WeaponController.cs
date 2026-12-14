using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class WeaponController : MonoBehaviour
{
    public WeaponData currentWeapon;
    public Transform muzzlePoint;
    public Camera playerCamera;
    public LayerMask hittableLayers = ~0;
    public GameObject muzzleFlash;
    public HandView handView;
    [Tooltip("Necesario para el retroceso: sin esto, recoilForce en el arma no hace nada.")]
    public PlayerMovement playerMovement;

    [Header("Estadísticas de daño")]
    [Tooltip("Multiplica el daño de todas las armas. 1 = normal, 2 = doble.")]
    [Min(0f)] public float damageMultiplier = 1f;

    [Tooltip("Probabilidad de crítico en porcentaje. 0 = nunca, 100 = siempre.")]
    [Range(0f, 100f)] public float critChance = 5f;

    [Tooltip("Multiplicador del crítico. Se aplica sobre el daño ya multiplicado.")]
    [Min(1f)] public float critDamage = 2f;

    [Header("Estadísticas de proyectil")]
    [Tooltip("Proyectiles por disparo. Salen uno tras otro y gastan una sola bala.")]
    [Min(1)] public int PROJECTILE_COUNT = 1;

    [Tooltip("Veces que el proyectil salta a otro enemigo cercano.")]
    [Min(0)] public int PROJECTILE_BOUNCES = 0;

    [Tooltip("Velocidad del proyectil en porcentaje. 100 = normal, 200 = doble.")]
    [Min(1)] public int PROJECTILE_SPEED = 100;

    [Tooltip("Segundos entre cada proyectil extra.")]
    [Min(0f)] public float projectileInterval = 0.2f;

    [Tooltip("Distancia máxima para buscar el siguiente enemigo al rebotar.")]
    [Min(0f)] public float bounceRadius = 10f;

    // NUEVO (fase 2): estadísticas de arma. Las escribe PlayerInventory (100 = normal).
    [Header("Estadísticas de arma (las escribe PlayerInventory)")]
    [Tooltip("Velocidad de ataque en porcentaje. 100 = normal, 200 = el doble de rápido.")]
    [Min(1)] public int attackSpeedPercent = 100;

    [Tooltip("Velocidad de recarga en porcentaje. 100 = normal, 200 = recarga el doble de rápido.")]
    [Min(1)] public int reloadSpeedPercent = 100;

    [Tooltip("Alcance en porcentaje. 100 = normal.")]
    [Min(1)] public int rangePercent = 100;

    [Tooltip("Empuje a los enemigos en porcentaje. 100 = normal.")]
    [Min(0)] public int knockbackPercent = 100;

    // NUEVO (fase 3): bonos del ARMA EQUIPADA. Los escribe PlayerInventory a partir de los bonos propios de cada arma.
    [Header("Bonos del arma equipada (los escribe PlayerInventory)")]
    [Tooltip("% de daño extra de ESTA arma. 10 = +10%.")]
    public int weaponDamageBonus = 0;

    [Tooltip("Puntos de % extra de probabilidad de crítico de esta arma.")]
    public int weaponCritChanceBonus = 0;

    [Tooltip("Puntos de % extra al multiplicador crítico de esta arma. 8 = +0.08x.")]
    public int weaponCritDamageBonus = 0;

    [Header("Impacto en enemigos (ragdoll)")]
    [Tooltip("Capa de los enemigos, usada para buscar rebotes. En Nothing busca en todas.")]
    public LayerMask enemyLayer;
    public float hitForce = 8f;

    [Header("Bala visual")]
    [Tooltip("Modelo de la bala. El daño se aplica cuando llega al objetivo.")]
    public GameObject bulletPrefab;
    public float bulletSpeed = 120f;
    [Tooltip("Distancia al punto de impacto a la que se considera que la bala 'llegó'.")]
    public float bulletArrivalThreshold = 0.05f;
    public BulletCasingEjector bulletCasingEjector;

    [Header("Particulas de impacto")]
    public GameObject impactParticlesPrefab;
    public float impactParticlesLifetime = 2f;

    [Header("Retroceso visual en automático")]
    [Tooltip("En armas automáticas la mano se queda atrás este múltiplo del fireRate después de cada disparo. Un poco más de 1 evita que regrese entre disparo y disparo mientras mantienes el click.")]
    [Min(1f)] public float automaticHoldMultiplier = 1.25f;

    int currentAmmo;
    float nextFireTime;
    bool isReloading;
    Coroutine muzzleRoutine;
    Coroutine reloadRoutine;

    // NUEVO (fase 2): valores efectivos del arma con las estadísticas aplicadas.
    float FireInterval => currentWeapon.fireRate / Mathf.Max(0.01f, attackSpeedPercent / 100f);
    float EffectiveRange => currentWeapon.range * Mathf.Max(0.01f, rangePercent / 100f);
    float EffectiveHitForce => hitForce * Mathf.Max(0f, knockbackPercent / 100f);
    float EffectiveReloadTime => currentWeapon.reloadTime / Mathf.Max(0.01f, reloadSpeedPercent / 100f);

    void Start()
    {
        EquipWeapon(currentWeapon);

        if (handView != null)
            handView.SetHandSprite(HandSpriteState.glock_Normal, false);
    }

    public void EquipWeapon(WeaponData weapon)
    {
        // Cancela la recarga del arma anterior.
        if (reloadRoutine != null)
        {
            StopCoroutine(reloadRoutine);
            reloadRoutine = null;
        }

        currentWeapon = weapon;
        currentAmmo = weapon.magazineSize;
        isReloading = false;

        if (handView != null)
            handView.ResetRecoil();
    }

    void Update()
    {
        if (isReloading) return;

        bool wantsToFire = currentWeapon.isAutomatic ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);

        if (wantsToFire && Time.time >= nextFireTime)
        {
            TryFire();
        }

        // !isReloading evita dos recargas si TryFire ya inició una en este frame.
        if (!isReloading && Input.GetKeyDown(KeyCode.R) && currentAmmo < currentWeapon.magazineSize)
        {
            reloadRoutine = StartCoroutine(Reload());
        }
    }

    /// <summary>
    /// Calcula el daño final: base x multiplicador (global y del arma), y si sale crítico, x critDamage (global + del arma).
    /// Úsalo desde cualquier otra fuente de daño (melee, granadas, etc.).
    /// </summary>
    public int CalculateDamage(int baseDamage, out bool isCrit)
    {
        // NUEVO (fase 3): la probabilidad de crítico suma el bono propio del arma equipada.
        float totalCritChance = critChance + weaponCritChanceBonus;
        isCrit = totalCritChance >= 100f || Random.value * 100f < totalCritChance;

        // NUEVO (fase 3): el bono de daño del arma multiplica aparte del multiplicador global.
        float damage = baseDamage * damageMultiplier * (1f + weaponDamageBonus / 100f);

        if (isCrit)
            damage *= critDamage + weaponCritDamageBonus / 100f; // NUEVO (fase 3)

        if (damage <= 0f)
            return 0;

        // Redondeo normal (0.5 sube), con un mínimo de 1.
        return Mathf.Max(1, Mathf.FloorToInt(damage + 0.5f));
    }

    // ---------- Disparo ----------

    void TryFire()
    {
        if (currentAmmo <= 0)
        {
            reloadRoutine = StartCoroutine(Reload());
            return;
        }

        currentAmmo--;
        nextFireTime = Time.time + FireInterval; // NUEVO (fase 2): era currentWeapon.fireRate

        // El empuje al jugador va una sola vez, sin importar cuántos proyectiles salgan.
        if (currentWeapon.recoilForce > 0f && playerMovement != null)
        {
            playerMovement.ApplyExternalForce(-playerCamera.transform.forward * currentWeapon.recoilForce);
        }

        StartCoroutine(FireBurst(currentWeapon));
    }

    IEnumerator FireBurst(WeaponData weapon)
    {
        int count = Mathf.Max(1, PROJECTILE_COUNT);

        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                yield return new WaitForSeconds(projectileInterval);

                // Si cambiaste de arma, se cancela el resto de la ráfaga.
                if (currentWeapon != weapon) yield break;
            }

            FireProjectile();
        }
    }

    void FireProjectile()
    {
        Vector3 direction = ApplySpread(playerCamera.transform.forward);
        Vector3 targetPoint = playerCamera.transform.position + direction * EffectiveRange; // NUEVO (fase 2): era currentWeapon.range
        Vector3 impactNormal = -direction;
        Collider hitCollider = null;
        Component enemy = null;
        bool isHeadshot = false;

        if (Physics.Raycast(playerCamera.transform.position, direction, out RaycastHit hit, EffectiveRange, hittableLayers)) // NUEVO (fase 2): era currentWeapon.range
        {
            targetPoint = hit.point;
            impactNormal = hit.normal;
            hitCollider = hit.collider;
            enemy = hit.collider.GetComponentInParent<IDamageable>() as Component;
            isHeadshot = hit.collider.CompareTag("Head");
        }

        if (SoundManager.Instance != null)
        {
            AudioClip randomSound = currentWeapon.GetRandomFireSound();

            if (randomSound != null)
            {
                SoundManager.Instance.PlaySound(
                    0,
                    randomSound,
                    currentWeapon.fireVolume,
                    currentWeapon.firePitchVariance
                );
            }
        }

        ShowMuzzleFlash();

        if (handView != null)
            handView.SetHandSprite(HandSpriteState.glock_Shotting, false);

        ApplyHandRecoil();

        if (bulletCasingEjector != null)
            bulletCasingEjector.Eject();

        StartCoroutine(ProjectileRoutine(targetPoint, impactNormal, hitCollider, enemy, isHeadshot, currentWeapon.damage));
    }

    // ---------- Proyectil y rebotes ----------

    IEnumerator ProjectileRoutine(Vector3 destination, Vector3 impactNormal, Collider target, Component enemy, bool isHeadshot, int baseDamage)
    {
        Vector3 position = muzzlePoint != null ? muzzlePoint.position : playerCamera.transform.position;
        GameObject bullet = null;

        if (bulletPrefab != null)
            bullet = Instantiate(bulletPrefab, position, LookAt(position, destination));

        bool didHit = target != null;
        bool hitsEnemy = enemy != null;
        int bouncesLeft = Mathf.Max(0, PROJECTILE_BOUNCES);
        float speed = Mathf.Max(0.1f, bulletSpeed * Mathf.Max(1, PROJECTILE_SPEED) / 100f);
        HashSet<Component> alreadyHit = new HashSet<Component>();

        // Punto de impacto relativo al objetivo, para seguirlo si se mueve.
        Vector3 localPoint = didHit ? target.transform.InverseTransformPoint(destination) : Vector3.zero;

        while (true)
        {
            Vector3 legStart = position;

            while (Vector3.Distance(position, destination) > bulletArrivalThreshold)
            {
                if (target != null)
                    destination = target.transform.TransformPoint(localPoint);

                position = Vector3.MoveTowards(position, destination, speed * Time.deltaTime);

                if (bullet != null)
                    bullet.transform.SetPositionAndRotation(position, LookAt(position, destination));

                yield return null;
            }

            if (!didHit) break;

            if (impactParticlesPrefab != null)
            {
                GameObject particles = Instantiate(impactParticlesPrefab, destination, Quaternion.LookRotation(impactNormal));
                Destroy(particles, impactParticlesLifetime);
            }

            Vector3 travelDirection = (destination - legStart).normalized;

            // "enemy" puede ser null aquí si otro proyectil lo mató durante el vuelo.
            if (enemy != null)
                DealDamage(enemy, baseDamage, destination, isHeadshot);

            if (target != null && target.attachedRigidbody != null)
                target.attachedRigidbody.AddForce(travelDirection * EffectiveHitForce, ForceMode.Impulse); // NUEVO (fase 2): era hitForce

            if (!hitsEnemy) break;

            alreadyHit.Add(enemy);

            if (bouncesLeft <= 0 || !TryFindBounceTarget(destination, alreadyHit, out target, out enemy))
                break;

            bouncesLeft--;
            isHeadshot = false;

            Vector3 nextPoint = target.bounds.center;
            localPoint = target.transform.InverseTransformPoint(nextPoint);
            impactNormal = (destination - nextPoint).sqrMagnitude > 0.0001f ? (destination - nextPoint).normalized : Vector3.up;
            destination = nextPoint;
        }

        if (bullet != null)
            Destroy(bullet);
    }

    void DealDamage(Component enemy, int baseDamage, Vector3 hitPoint, bool isHeadshot)
    {
        int finalDamage = CalculateDamage(baseDamage, out _);

        // Los enemigos con IHitReceiver reciben punto de impacto y headshot.
        if (enemy is IHitReceiver detailed)
            detailed.TakeDamage(finalDamage, hitPoint, isHeadshot);
        else if (enemy is IDamageable damageable)
            damageable.TakeDamage(finalDamage);
    }

    /// <summary>Busca el enemigo más cercano, visible y que este proyectil no haya golpeado.</summary>
    bool TryFindBounceTarget(Vector3 from, HashSet<Component> alreadyHit, out Collider bestCollider, out Component bestEnemy)
    {
        bestCollider = null;
        bestEnemy = null;
        float bestDistance = float.MaxValue;
        int mask = enemyLayer.value != 0 ? enemyLayer.value : ~0;

        foreach (Collider col in Physics.OverlapSphere(from, bounceRadius, mask))
        {
            Component candidate = col.GetComponentInParent<IDamageable>() as Component;

            if (candidate == null || alreadyHit.Contains(candidate)) continue;

            float distance = (col.bounds.center - from).sqrMagnitude;

            if (distance >= bestDistance || IsPathBlocked(from, col.bounds.center)) continue;

            bestDistance = distance;
            bestCollider = col;
            bestEnemy = candidate;
        }

        return bestEnemy != null;
    }

    /// <summary>True si hay una pared u obstáculo fijo entre los dos puntos.</summary>
    bool IsPathBlocked(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;

        foreach (RaycastHit hit in Physics.RaycastAll(from, delta.normalized, delta.magnitude, hittableLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.rigidbody != null) continue; // casquillos y objetos sueltos
            if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;
            if (hit.collider.GetComponentInParent<PlayerHealth>() != null) continue;

            return true;
        }

        return false;
    }

    static Quaternion LookAt(Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
    }

    // ---------- Efectos ----------

    void ApplyHandRecoil()
    {
        if (handView == null || currentWeapon.handRecoil == null) return;

        HandRecoilProfile profile = currentWeapon.handRecoil;
        float hold = profile.recoveryDelay;

        // Semi-automática: golpe y regresa casi de inmediato.
        // Automática: la mano se queda atrás hasta el siguiente disparo, así no "tiembla" ida y vuelta.
        if (currentWeapon.isAutomatic)
            hold = Mathf.Max(hold, FireInterval * automaticHoldMultiplier); // NUEVO (fase 2): era currentWeapon.fireRate

        handView.AddRecoil(profile, hold);
    }

    void ShowMuzzleFlash()
    {
        if (muzzleRoutine != null) StopCoroutine(muzzleRoutine);
        muzzleRoutine = StartCoroutine(MuzzleFlashRoutine());
    }

    IEnumerator MuzzleFlashRoutine()
    {
        if (muzzleFlash != null)
        {
            float randomAngle = Random.Range(0f, 360f);
            muzzleFlash.transform.Rotate(0f, 0f, randomAngle, Space.Self);
            muzzleFlash.SetActive(true);
        }

        yield return new WaitForSeconds(0.2f);

        if (muzzleFlash != null)
            muzzleFlash.SetActive(false);

        if (handView != null)
            handView.SetHandSprite(HandSpriteState.glock_Normal, false);

        muzzleRoutine = null;
    }

    Vector3 ApplySpread(Vector3 baseDirection)
    {
        if (currentWeapon.spread <= 0f) return baseDirection;

        float x = Random.Range(-currentWeapon.spread, currentWeapon.spread);
        float y = Random.Range(-currentWeapon.spread, currentWeapon.spread);
        return Quaternion.Euler(x, y, 0f) * baseDirection;
    }

    IEnumerator Reload()
    {
        isReloading = true;
        yield return new WaitForSeconds(EffectiveReloadTime); // NUEVO (fase 2): era currentWeapon.reloadTime
        currentAmmo = currentWeapon.magazineSize;
        isReloading = false;
        reloadRoutine = null;
    }
}
