using UnityEngine;

/// <summary>
/// ★2026-11-25 캐릭터가 '말하는' 말풍선(기린·애벌레·눈사람·오징어·조교) — 둥근 네모 + 말하는 쪽으로 완만하게 휘는 가는 꼬리.
/// 테이블의 '생각'은 구름(ThoughtBubbleUI), 키 안내는 동그란 말풍선(KeyBubbleUI)과 구분된다.
/// 크기는 글에 맞추고, 글자 크기·글꼴·테두리 두께는 구름과 같다(ThoughtBubbleUI.TextSize / OutlineWidth).
/// 좌표는 ThoughtBubbleUI.Begin()의 1920×1080 가상 화면. OnGUI(Repaint) 안에서만.
/// </summary>
public static class SpeechBubbleUI
{
    public const float PadX = 34f, PadY = 22f, Radius = 34f, MaxLineWidth = 620f;
    // 꼬리(가상 px) — 사용자 참고 그림의 비율: 밑변 ≈ 글자 크기의 0.73배, 길이 ≈ 1.7배, 양쪽 선이 같은 쪽으로 완만하게 휘는 발톱 모양
    // ★사용자 요청으로 더 작고 귀엽게(밑변 29→22, 길이 68→42) + 더 많이 휘게(10~18° → 18~30°)
    public const float TailHalf = 11f, TailLength = 42f, TailMinLength = 20f, TailDepth = 26f;
    const float TailTurnMin = 18f, TailTurnMax = 30f;   // 밑동이 '밑동→끝 직선'에서 몸통 수직 쪽으로 돌아가 있는 각(도) — 클수록 많이 휨
    const int TailTexel = 2;   // 꼬리 그림 배율(가상 px당 텍셀)
    static readonly Color Ink = new Color(.025f, .025f, .025f);
    class TailShape { public Texture2D art; public Rect box; }
    static readonly System.Collections.Generic.Dictionary<int, TailShape> tails = new System.Collections.Generic.Dictionary<int, TailShape>();
    static GUIStyle text;

    /// <summary>휜 꼬리 그림(흰 면 + 양옆 테두리)을 굽는다(각도 2°·길이 4px 단위로 한 번씩만).
    /// 꼬리 좌표: 원점 = 밑변 가운데(몸통 가장자리), +y = 밑동→끝 직선(끝은 (0, length)). 가운데 선은 2차 베지어이고
    /// 밑동에서는 직선보다 turn도만큼 왼쪽(−x)으로 나갔다가 끝에서 직선으로 돌아온다 → 양쪽 선이 같은 쪽으로 휜다.
    /// 밑동은 몸통 속으로 TailDepth만큼 곧게 들어가 있어서(나중에 흰 몸통이 덮음) 이음매가 안 벌어진다.</summary>
    static TailShape TailArt(float turn, float length)
    {
        int turnKey = Mathf.RoundToInt(turn / 2f), lengthKey = Mathf.RoundToInt(length / 4f), key = turnKey * 1000 + lengthKey;
        if (tails.TryGetValue(key, out var hit) && hit.art != null) return hit;
        turn = turnKey * 2f; length = lengthKey * 4f;
        float stroke = ThoughtBubbleUI.OutlineWidth, radians = turn * Mathf.Deg2Rad;
        var start = new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians));   // 밑동이 나가는 방향
        const int curve = 26; var points = new Vector2[curve + 2]; var half = new float[curve + 2];
        points[0] = -start * (TailDepth + 6f); half[0] = TailHalf;
        Vector2 p1 = start * (length * .5f), p2 = new Vector2(0f, length);
        for (int i = 0; i <= curve; i++)
        {
            float t = i / (float)curve, u = 1f - t;
            points[i + 1] = 2f * u * t * p1 + t * t * p2;
            half[i + 1] = TailHalf * Mathf.Pow(u, 1.1f);   // 끝으로 갈수록 가늘게
        }
        float margin = TailHalf + stroke + 3f; Vector2 min = points[0], max = points[0];
        foreach (var point in points) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
        var box = Rect.MinMaxRect(min.x - margin, min.y, max.x + margin, max.y + stroke + 4f);
        int width = Mathf.CeilToInt(box.width * TailTexel), height = Mathf.CeilToInt(box.height * TailTexel);
        var art = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Speech tail", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
        {
            var p = new Vector2(box.xMin + (x + .5f) / TailTexel, box.yMin + (y + .5f) / TailTexel);
            float inside = float.NegativeInfinity;   // 면 안쪽이면 +, 바깥이면 −(가상 px)
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 a = points[i], ab = points[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                inside = Mathf.Max(inside, Mathf.Lerp(half[i], half[i + 1], t) - (p - (a + ab * t)).magnitude);
            }
            float fill = Mathf.Clamp01(inside * TailTexel + .5f), ink = Mathf.Clamp01((inside + stroke) * TailTexel + .5f);
            float shade = Mathf.Lerp(Ink.r, 1f, ink > 0f ? fill / ink : 0f);
            pixels[y * width + x] = new Color(shade, shade, shade, ink);
        }
        art.SetPixels32(pixels); art.Apply(false, true);
        var shape = new TailShape { art = art, box = box }; tails[key] = shape; return shape;
    }

    /// <summary>글에 맞는 말풍선 크기. 한 줄이 MaxLineWidth를 넘으면 고르게 두세 줄로 나눈다. wrapped = 나눈 글.</summary>
    public static Vector2 Measure(string words, out string wrapped, int fontSize = ThoughtBubbleUI.TextSize)
    {
        words = L.Text(words); wrapped = words; Vector2 size = Vector2.zero;
        for (int lines = 1; lines <= 3; lines++)
        {
            wrapped = ThoughtBubbleUI.Balance(words, lines, fontSize, out size);
            if (size.x <= MaxLineWidth) break;
        }
        return new Vector2(Mathf.Max(size.x + 2f * PadX, 2f * Radius + 2f * TailHalf), size.y + 2f * PadY);
    }

    /// <summary>말하는 쪽(speaker, 반지름 speakerRadius) 옆 위에 말풍선 자리를 잡는다 — 화면 밖으로 안 나가고 말하는 쪽을 가리지 않게.</summary>
    public static Rect Place(Vector2 speaker, float speakerRadius, Vector2 size, bool preferLeft)
    {
        Rect best = default; float bestCost = float.PositiveInfinity;
        var avoid = new Rect(speaker.x - speakerRadius, speaker.y - speakerRadius, speakerRadius * 2f, speakerRadius * 2f);
        for (int n = 0; n < 4; n++)
        {
            bool left = (n % 2 == 0) == preferLeft; bool high = n < 2;
            float x = left ? speaker.x - speakerRadius - 46f - size.x : speaker.x + speakerRadius + 46f;
            float y = high ? speaker.y - speakerRadius * .4f - 30f - size.y : speaker.y - size.y * .5f;
            var r = new Rect(Mathf.Clamp(x, 24f, ThoughtBubbleUI.VW - size.x - 24f), Mathf.Clamp(y, 130f, ThoughtBubbleUI.VH - size.y - 40f), size.x, size.y);
            float cost = n * 10f + (r.Overlaps(avoid) ? 10000f : 0f) + Mathf.Abs(r.x - x) + Mathf.Abs(r.y - y);
            if (cost < bestCost) { bestCost = cost; best = r; }
        }
        return best;
    }

    /// <summary>둥근 네모 몸통 + target 쪽으로 살짝 휘는 꼬리 + 글.
    /// 순서: 검은 몸통(테두리만큼 큼) → 꼬리(흰 면+옆 테두리, 밑동은 몸통 속) → 흰 몸통. 그래서 몸통과 꼬리의 테두리가 한 줄로 이어진다.</summary>
    public static void Draw(Rect body, Vector2 target, float alpha, string words, int fontSize = ThoughtBubbleUI.TextSize)
    {
        if (Event.current.type != EventType.Repaint || alpha <= 0f) return;
        float stroke = ThoughtBubbleUI.OutlineWidth, radius = Mathf.Min(Radius, body.height * .5f);
        var old = GUI.color; GUI.color = Color.white;
        RoundRect(new Rect(body.x - stroke, body.y - stroke, body.width + 2f * stroke, body.height + 2f * stroke), new Color(Ink.r, Ink.g, Ink.b, alpha), radius + stroke);
        Tail(body, radius, target, alpha);
        RoundRect(body, new Color(1f, 1f, 1f, alpha), radius);
        if (!string.IsNullOrEmpty(words))
        {
            if (text == null) { text = HandUI.Style(fontSize, Color.black, thin: true); text.wordWrap = false; }
            text.fontSize = fontSize;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(body, words, text);
        }
        GUI.color = old;
    }

    static void RoundRect(Rect r, Color color, float radius) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);

    // 둥근 네모의 부호 거리(안쪽이면 −)와 가장자리 바깥 방향
    static float Distance(Rect body, float radius, Vector2 p)
    {
        var q = new Vector2(Mathf.Abs(p.x - body.center.x) - (body.width * .5f - radius), Mathf.Abs(p.y - body.center.y) - (body.height * .5f - radius));
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
    }
    static Vector2 Outward(Rect body, float radius, Vector2 p)
    {
        var q = new Vector2(Mathf.Abs(p.x - body.center.x) - (body.width * .5f - radius), Mathf.Abs(p.y - body.center.y) - (body.height * .5f - radius));
        Vector2 n = q.x > 0f && q.y > 0f ? q.normalized : q.x > q.y ? Vector2.right : Vector2.up;
        return new Vector2(n.x * (p.x < body.center.x ? -1f : 1f), n.y * (p.y < body.center.y ? -1f : 1f));
    }

    // 꼬리: 말하는 쪽에 가까운 가장자리(모서리의 둥근 부분 포함)에서 나와 target 쪽으로 완만하게 휜다. 끝은 root→target 직선 위.
    static void Tail(Rect body, float radius, Vector2 target, float alpha)
    {
        if (Distance(body, radius, target) <= 0f) return;
        // 밑동 = 몸통 가운데 가로줄에서 target에 가장 가까운 점 → target으로 가는 선이 가장자리를 뚫고 나오는 곳
        float cap = Mathf.Min(body.height * .5f, body.width * .5f);
        var inner = new Vector2(Mathf.Clamp(target.x, body.xMin + cap, body.xMax - cap), body.center.y);
        float lo = 0f, hi = 1f;
        for (int n = 0; n < 22; n++) { float mid = (lo + hi) * .5f; if (Distance(body, radius, Vector2.Lerp(inner, target, mid)) < 0f) lo = mid; else hi = mid; }
        Vector2 root = Vector2.Lerp(inner, target, lo), normal = Outward(body, radius, root);
        Vector2 toTarget = target - root; float distance = toTarget.magnitude; if (distance < 14f) return;
        // 각도는 '위(0,-1)에서 시계 방향'
        float toward = Mathf.Atan2(toTarget.x, -toTarget.y) * Mathf.Rad2Deg, outward = Mathf.Atan2(normal.x, -normal.y) * Mathf.Rad2Deg;
        // 밑동은 가장자리에 수직인 쪽으로 조금 돌아 나가고(그만큼 휨), 거의 수직으로 나갈 때는 아래쪽으로 기운다
        float lean = Mathf.DeltaAngle(toward, outward); if (Mathf.Abs(lean) < 3f) lean = Mathf.DeltaAngle(toward, 180f);
        float turn = Mathf.Clamp(Mathf.Abs(lean) * .8f, TailTurnMin, TailTurnMax), side = lean > 0f ? -1f : 1f;   // 그림은 밑동이 반시계 쪽 → 시계 쪽이면 좌우 뒤집기
        var shape = TailArt(turn, Mathf.Clamp(distance - 2f, TailMinLength, TailLength));
        var matrix = GUI.matrix; var old = GUI.color;
        GUI.matrix = matrix * Matrix4x4.TRS(root, Quaternion.Euler(0f, 0f, toward), new Vector3(side, 1f, 1f)) * Matrix4x4.TRS(-root, Quaternion.identity, Vector3.one);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(new Rect(root.x + shape.box.xMin, root.y - shape.box.yMax, shape.box.width, shape.box.height), shape.art, ScaleMode.StretchToFill, true);
        GUI.matrix = matrix; GUI.color = old;
    }

    /// <summary>화면 좌표(GUI px, 위가 0)의 말하는 쪽 옆에 대사를 그린다 — 자리 잡기부터 꼬리까지 한 번에.</summary>
    public static void Say(string words, Vector2 screenSpeaker, bool preferLeft, float screenRadius = 45f, float alpha = 1f)
    {
        float scale = ThoughtBubbleUI.Scale, origin = (Screen.width - ThoughtBubbleUI.VW * scale) * .5f;
        var speaker = new Vector2((screenSpeaker.x - origin) / scale, screenSpeaker.y / scale);
        float radius = Mathf.Clamp(screenRadius / scale, 32f, 100f);
        ThoughtBubbleUI.Begin();
        var size = Measure(words, out string wrapped);
        var body = Place(speaker, radius, size, preferLeft);
        // 꼬리 끝은 말하는 쪽의 가장자리(몸통 쪽)에서 멈춘다
        Vector2 toBody = body.center - speaker;
        Vector2 tip = speaker + (toBody.sqrMagnitude > 1f ? toBody.normalized : Vector2.up) * radius * .85f;
        Draw(body, tip, alpha, wrapped);
        ThoughtBubbleUI.End();
    }
}
