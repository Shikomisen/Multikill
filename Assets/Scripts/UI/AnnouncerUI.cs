// AnnouncerUI — the Halo-style callout layer. Big center text, holds then
// fades. Audio hooks come later; text makes the ladder testable now.
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class AnnouncerUI : MonoBehaviour
{
    public static AnnouncerUI Instance { get; private set; }

    private Text main;
    private Text sub;
    private Coroutine fade;

    void Awake()
    {
        Instance = this;
        Canvas canvas = UIFactory.CreateCanvas("MultikillAnnouncer", 20);
        main = UIFactory.CreateText(canvas.transform, "Main",
            new Vector2(0.1f, 0.68f), new Vector2(0.9f, 0.8f), 72, TextAnchor.MiddleCenter);
        sub = UIFactory.CreateText(canvas.transform, "Sub",
            new Vector2(0.1f, 0.63f), new Vector2(0.9f, 0.68f), 28, TextAnchor.MiddleCenter);
        main.text = "";
        sub.text = "";
    }

    public void Announce(string title, string subtitle, Color color)
    {
        main.text = title;
        main.color = color;
        sub.text = subtitle;
        sub.color = Color.white;
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(Fade());
    }

    private IEnumerator Fade()
    {
        SetAlpha(1f);
        yield return new WaitForSeconds(1.2f);
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            SetAlpha(1f - t);
            yield return null;
        }
        SetAlpha(0f);
    }

    private void SetAlpha(float a)
    {
        Color cm = main.color; cm.a = a; main.color = cm;
        Color cs = sub.color; cs.a = a; sub.color = cs;
    }
}
