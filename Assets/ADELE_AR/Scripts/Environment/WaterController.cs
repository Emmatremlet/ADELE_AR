using UnityEngine;

[ExecuteAlways]
public class WaterController : MonoBehaviour
{
    public Material waterMat;
    public float waveSpeed = 0.0001f;
    public float waveStrength = 0.02f;
    private Vector2 offset;

    void Update()
    {
        if (!waterMat) return;
        offset.x += waveSpeed * Time.deltaTime;
        offset.y += waveSpeed * Time.deltaTime;
        waterMat.SetTextureOffset("_BaseMap", offset);
    }
}