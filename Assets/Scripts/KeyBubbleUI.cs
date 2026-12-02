using UnityEngine;

/// <summary>
/// ★2026-11-25 키 안내 말풍선 = 우주 씬의 동그란 손그림 말풍선(Guide/Space/BubbleRound.png)에 키캡만 넣은 것.
/// 그림 전체를 원 중심으로 돌려서 꼬리가 늘 대상(다리·테이블)을 가리킨다. 글은 없다.
/// 좌표는 ThoughtBubbleUI.Begin()의 1920×1080 가상 화면. OnGUI(Repaint) 안에서만.
/// </summary>
public static class KeyBubbleUI
{
    // BubbleRound.png(512×640): 원 중심 (256,262) 반지름 226, 꼬리 끝 (262,606) = 중심에서 아래로 344
    const float ArtWidth = 512f, ArtHeight = 640f, ArtCenterX = 256f, ArtCenterY = 262f, ArtRadius = 226f;
    /// <summary>원 중심에서 꼬리 끝까지의 거리 ÷ 반지름.</summary>
    public const float TailReach = 344f / ArtRadius;
    static readonly Color Ink = new Color(.11f, .12f, .13f);
    static GUIStyle label;

    /// <summary>키 묶음(가로 width × 세로 height)이 들어가는 원의 반지름.</summary>
    public static float RadiusFor(float width, float height, float padding = 20f, float minimum = 62f)
        => Mathf.Max(minimum, Mathf.Sqrt(width * width + height * height) * .5f + padding);

    /// <summary>center에 반지름 radius인 동그란 말풍선을 그리고 꼬리를 target 쪽으로 돌린다.</summary>
    public static void Draw(Texture2D art, Vector2 center, float radius, Vector2 target, float alpha)
    {
        if (Event.current.type != EventType.Repaint || alpha <= 0f) return;
        if (art == null)
        {
            // 그림이 연결되지 않았을 때: 꼬리 없는 흰 동그라미(테두리만)
            var circle = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
            Round(new Rect(circle.x - 3f, circle.y - 3f, circle.width + 6f, circle.height + 6f), new Color(Ink.r, Ink.g, Ink.b, alpha), radius + 3f);
            Round(circle, new Color(1f, 1f, 1f, alpha), radius);
            return;
        }
        float k = radius / ArtRadius;
        var rect = new Rect(center.x - ArtCenterX * k, center.y - ArtCenterY * k, ArtWidth * k, ArtHeight * k);
        Vector2 dir = target - center;
        float angle = dir.sqrMagnitude > 1f ? Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg : 0f;   // 아래(0,1)를 dir로 돌리는 각
        var matrix = GUI.matrix; var old = GUI.color;
        GUI.matrix = matrix * Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, angle), Vector3.one) * Matrix4x4.TRS(-center, Quaternion.identity, Vector3.one);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(rect, art, ScaleMode.StretchToFill, true);
        GUI.matrix = matrix; GUI.color = old;
    }

    /// <summary>키캡 하나: 진한 테두리 + 다리 색으로 물든 면 + 아래 색 띠 + 글자. 누르면 살짝 내려가고 진해진다.
    /// lit = 이미 눌러 본 키(진한 색 유지), done = 끝낸 단계(초록), dim = 아직 차례가 아닌 단계(흐리게).</summary>
    public static void Key(Rect r, string text, Color tint, bool hasTint, bool pressed, bool lit, bool done, bool dim, float alpha)
    {
        if (Event.current.type != EventType.Repaint || alpha <= 0f) return;
        if (pressed) r.y += 3f;
        float a = alpha * (dim ? .45f : 1f);
        Color face = done ? new Color(.66f, .86f, .60f) : hasTint ? Color.Lerp(Color.white, tint, pressed ? .8f : lit ? .6f : .22f) : pressed ? new Color(.82f, .84f, .86f) : Color.white;
        var old = GUI.color; GUI.color = Color.white;
        Round(r, new Color(Ink.r, Ink.g, Ink.b, a), 9f);
        Round(new Rect(r.x + 2.5f, r.y + 2.5f, r.width - 5f, r.height - 5f), new Color(face.r, face.g, face.b, a), 7f);
        if (hasTint && !done) Round(new Rect(r.x + 6f, r.yMax - 10f, r.width - 12f, 5f), new Color(tint.r, tint.g, tint.b, a), 2.5f);
        if (label == null) label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
        label.font = LocaleFonts.Body;   // 키 글자는 고딕(개구체 1은 I처럼 보임)
        label.fontSize = Mathf.RoundToInt(r.height * (text.Length > 2 ? .27f : text.Length == 2 ? .42f : .58f));
        label.normal.textColor = label.hover.textColor = label.active.textColor = label.focused.textColor = new Color(0f, 0f, 0f, a);   // 얇은 글꼴이라 순검정이어야 또렷함
        GUI.Label(new Rect(r.x, r.y - r.height * .05f, r.width, r.height), text, label);
        GUI.color = old;
    }

    static void Round(Rect r, Color c, float radius) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Lin(c), 0f, radius);
    // DrawTexture의 color 인자는 선형 색(프로젝트 = Linear)
    static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
}
