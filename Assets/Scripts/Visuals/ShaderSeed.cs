using UnityEngine;

// Gives its renderer a random _Seed, so copies of one procedural look (bolts in flight) don't animate in step.
[RequireComponent(typeof(Renderer))]
public class ShaderSeed : MonoBehaviour
{
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    private void Awake()
    {
        var target = GetComponent<Renderer>();
        var block = new MaterialPropertyBlock();
        target.GetPropertyBlock(block);
        block.SetFloat(SeedId, Random.Range(0f, 100f));
        target.SetPropertyBlock(block);
    }
}
