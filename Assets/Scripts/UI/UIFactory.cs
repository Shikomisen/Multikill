// UIFactory — canvas/text/image builders so all UI lives in code with zero
// asset wiring. Uses legacy uGUI Text (no TextMeshPro import needed).
using UnityEngine;
using UnityEngine.UI;

public static class UIFactory
{
    private static Font cachedFont;

    public static Font GetFont()
    {
        if (cachedFont != null) return cachedFont;
        try { cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch { }
        if (cachedFont == null)
        {
            try { cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch { }
        }
        return cachedFont;
    }

    public static Canvas CreateCanvas(string name, int sortOrder)
    {
        GameObject go = new GameObject(name);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    public static Text CreateText(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, int fontSize, TextAnchor align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = GetFont();
        t.fontSize = fontSize;
        t.alignment = align;
        t.fontStyle = FontStyle.Bold;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Shadow sh = go.AddComponent<Shadow>();
        sh.effectDistance = new Vector2(2f, -2f);
        return t;
    }

    public static Image CreateImage(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return img;
    }
}
