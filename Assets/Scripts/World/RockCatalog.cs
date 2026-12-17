using UnityEngine;

[CreateAssetMenu(menuName = "Drill/Rock Catalog", fileName = "Rock Catalog")]
public sealed class RockCatalog : ScriptableObject
{
    [SerializeField] private RockTypeDefinition[] types = System.Array.Empty<RockTypeDefinition>();
    public int Count => types?.Length ?? 0;
    public RockTypeDefinition Get(int index) => index >= 0 && index < Count ? types[index] : null;
    public RockTypeDefinition Find(int id)
    {
        for (int i = 0; i < Count; i++) if (types[i] != null && types[i].TypeId == id) return types[i];
        return null;
    }
}
