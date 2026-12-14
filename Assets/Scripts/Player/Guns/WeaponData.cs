
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class HandRecoilProfile
{
    public bool enabled = true;

    [Header("Golpe por disparo")]
    public Vector3 positionKick = new Vector3(0f, 0.01f, -0.08f);
    public Vector3 rotationKick = new Vector3(-6f, 0f, 0f);
    public Vector3 positionRandomness = new Vector3(0.01f, 0.005f, 0.01f);
    public Vector3 rotationRandomness = new Vector3(1f, 1f, 2f);

    [Header("Límites")]
    public Vector3 maxPositionOffset = new Vector3(0.03f, 0.03f, 0.15f);
    public Vector3 maxRotationOffset = new Vector3(10f, 4f, 6f);

    [Header("Velocidades")]
    [Min(0.1f)] public float snappiness = 25f;
    [Min(0.1f)] public float returnSpeed = 8f;
    [Min(0f)] public float recoveryDelay = 0.03f;
}

[CreateAssetMenu(fileName = "New Weapon", menuName = "Weapons/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Header("Info")]
    public string weaponName;

    [Header("Disparo")]
    public int damage = 10;
    public float fireRate = 0.15f;
    public float range = 100f;
    public float spread = 0f;
    public bool isAutomatic = false;

    [Header("Retroceso del jugador")]
    public float recoilForce = 0f;

    [Header("Retroceso visual")]
    public HandRecoilProfile handRecoil = new HandRecoilProfile();

    [Header("Munición")]
    public int magazineSize = 12;
    public float reloadTime = 1.5f;

    [Header("Sonidos")]
    public List<AudioClip> fireSounds = new List<AudioClip>();
    [Range(0f, 1f)] public float fireVolume = 1f;
    [Range(0f, 0.5f)] public float firePitchVariance = 0.05f;

    public AudioClip GetRandomFireSound()
    {
        if (fireSounds == null || fireSounds.Count == 0)
            return null;

        List<AudioClip> validSounds = fireSounds.FindAll(sound => sound != null);

        if (validSounds.Count == 0)
            return null;

        return validSounds[UnityEngine.Random.Range(0, validSounds.Count)];
    }
}
