using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[CreateAssetMenu(fileName = "UpgradeCatalog", menuName = "Upgrades/Catalog")]
public class UpgradeCatalog : ScriptableObject
{
    [SerializeField] private List<UpgradeDefinition> definitions = new List<UpgradeDefinition>();

    private readonly List<UpgradeDefinition> valid = new List<UpgradeDefinition>();
    private readonly Dictionary<string, UpgradeDefinition> byId = new Dictionary<string, UpgradeDefinition>();

    public IReadOnlyList<UpgradeDefinition> Definitions => valid;

    public void Rebuild()
    {
        valid.Clear();
        byId.Clear();

        for (int i = 0; i < definitions.Count; i++)
        {
            UpgradeDefinition def = definitions[i];
            if (def == null) continue;

            if (string.IsNullOrEmpty(def.Id))
            {
                Debug.LogError("[UpgradeCatalog] '" + def.name + "' no tiene ID. Seleccionalo en el Project para que se genere.", def);
                continue;
            }

            if (byId.TryGetValue(def.Id, out UpgradeDefinition existing))
            {
                if (existing != def)
                    Debug.LogError("[UpgradeCatalog] ID duplicado entre '" + def.name + "' y '" + existing.name + "'. Usa 'Regenerar ID' en uno de los dos.", def);
                continue;
            }

            byId.Add(def.Id, def);
            valid.Add(def);
        }
    }

    public bool TryGetById(string id, out UpgradeDefinition definition)
    {
        definition = null;
        return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out definition);
    }

    public WeaponDefinition FindWeapon(WeaponData data)
    {
        if (data == null) return null;

        for (int i = 0; i < definitions.Count; i++)
        {
            WeaponDefinition weapon = definitions[i] as WeaponDefinition;
            if (weapon != null && weapon.WeaponData == data) return weapon;
        }

        return null;
    }

#if UNITY_EDITOR
    [ContextMenu("Recolectar todas las definiciones del proyecto")]
    private void CollectAll()
    {
        definitions.Clear();

        string[] guids = AssetDatabase.FindAssets("t:UpgradeDefinition");
        for (int i = 0; i < guids.Length; i++)
        {
            UpgradeDefinition def = AssetDatabase.LoadAssetAtPath<UpgradeDefinition>(AssetDatabase.GUIDToAssetPath(guids[i]));
            if (def != null) definitions.Add(def);
        }

        EditorUtility.SetDirty(this);
    }
#endif
}
