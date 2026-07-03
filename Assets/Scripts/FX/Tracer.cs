// Tracer — cheap neon lines so shots are readable. Color per weapon.
using UnityEngine;

public static class Tracer
{
    private static Material sharedMat;

    public static void Spawn(Vector3 from, Vector3 to, Color color)
    {
        if (sharedMat == null)
            sharedMat = new Material(Shader.Find("Sprites/Default"));

        GameObject go = new GameObject("Tracer");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.material = sharedMat;
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startWidth = 0.05f;
        lr.endWidth = 0.05f;
        lr.startColor = color;
        lr.endColor = color;
        Object.Destroy(go, 0.06f);
    }
}
