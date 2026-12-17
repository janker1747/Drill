using UnityEngine;

[CreateAssetMenu(menuName = "Drill/Artifact Catalog", fileName = "Artifact Catalog")]
public sealed class ArtifactCatalog : ScriptableObject
{
    [SerializeField] private ArtifactDefinition[] artifacts;
    public int Count => artifacts?.Length ?? 0;
    public ArtifactDefinition Get(int index) => index>=0 && index<Count ? artifacts[index] : null;
    public ArtifactDefinition Find(string id)
    {
        if(string.IsNullOrEmpty(id))return null;
        for(int i=0;i<Count;i++)if(artifacts[i]!=null && artifacts[i].Id==id)return artifacts[i];
        return null;
    }
}
