using UnityEngine;

public class VegetationScatter : MonoBehaviour
{
    [Header("Area")]
    public Transform ground;
    public Vector2 areaSize = new Vector2(80, 80);

    [Header("Avoid lake (ellipse)")]
    public Transform lake;
    public Vector2 lakeRadius = new Vector2(8, 6);
    public float lakeMargin = 1.5f;

    [Header("Prefabs & counts")]
    public GameObject[] treePrefabs;
    public int treeCount = 200;
    public GameObject[] bushPrefabs;
    public int bushCount = 100;
    public GameObject[] rockPrefabs;
    public int rockCount = 3;
    public GameObject[] birdPrefabs;
    public int birdCount = 10;

    [Header("Randomization")]
    public Vector2 scaleRange = new Vector2(10f, 20f);

    Transform generated;

    void OnValidate()
    {
        if (!generated)
        {
            var t = transform.Find("Generated");
            if (!t)
            {
                var go = new GameObject("Generated");
                go.transform.SetParent(transform, false);
                generated = go.transform;
            }
            else
                generated = t;
        }
    }

    bool IsInLake(Vector3 p)
    {
        if (!lake)
            return false;
        var lp = p - lake.position;
        float nx = lp.x / Mathf.Max(0.001f, lakeRadius.x + lakeMargin);
        float nz = lp.z / Mathf.Max(0.001f, lakeRadius.y + lakeMargin);
        return nx * nx + nz * nz <= 1f;
    }

    Vector3 RandomPos()
    {
        float x = Random.Range(-areaSize.x * 0.5f, areaSize.x * 0.5f);
        float z = Random.Range(-areaSize.y * 0.5f, areaSize.y * 0.5f);
        return new Vector3(x, 0f, z) + (ground ? ground.position : Vector3.zero);
    }

    void Spawn(GameObject prefab)
    {
        var pos = RandomPos();
        int guard = 0;
        while (IsInLake(pos) && guard++ < 100)
            pos = RandomPos();

        var go = Instantiate(
            prefab,
            pos,
            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
            generated
        );
        float s = Random.Range(scaleRange.x, scaleRange.y);
        go.transform.localScale = new Vector3(s, s, s);
        go.isStatic = true;
    }

    void SpawnBird(GameObject prefab)
    {
        var pos = RandomPos();
        int guard = 0;
        while (IsInLake(pos) && guard++ < 100)
            pos = RandomPos();

        var go = Instantiate(
            prefab,
            pos,
            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
            generated
        );

        float s = Random.Range(scaleRange.x, scaleRange.y);
        go.transform.localScale = new Vector3(s, s, s);

        go.isStatic = false;
    }

    [ContextMenu("Scatter Vegetation")]
    public void Scatter()
    {
        OnValidate();

        for (int i = generated.childCount - 1; i >= 0; i--)
#if UNITY_EDITOR
            DestroyImmediate(generated.GetChild(i).gameObject);
#else
            Destroy(generated.GetChild(i).gameObject);
#endif

        for (int i = 0; i < treeCount && treePrefabs.Length > 0; i++)
            Spawn(treePrefabs[Random.Range(0, treePrefabs.Length)]);

        for (int i = 0; i < bushCount && bushPrefabs.Length > 0; i++)
            Spawn(bushPrefabs[Random.Range(0, bushPrefabs.Length)]);

        for (int i = 0; i < rockCount && rockPrefabs.Length > 0; i++)
            Spawn(rockPrefabs[Random.Range(0, rockPrefabs.Length)]);
        
         for (int i = 0; i < birdCount && birdPrefabs.Length > 0; i++)
            SpawnBird(birdPrefabs[Random.Range(0, birdPrefabs.Length)]);
    }
}
