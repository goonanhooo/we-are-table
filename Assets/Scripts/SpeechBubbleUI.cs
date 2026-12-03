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
    // 꼬리(가상 px) — 몸통 가장자리의 두 점에서 나온 매끄러운 곡선 두 줄이 말하는 쪽으로 완만하게 휘며 뾰족한 끝에서 만난다.
    // ★2026-12-04 사용자: "꼬리가 자연스럽지 못해 … 튀어나온 부분 없이 매끄러운 두 개의 곡선, 아주 조금 더 날렵하게"
    //   → 굵기가 변하는 선(둥근 밑동이 불룩 튀어나옴)을 버리고 꼬리의 양쪽 선을 직접 2차 베지어로 그린다. 몸통과는 한 덩어리로 합쳐 테두리가 한 줄.
    public const float TailHalf = 12f, TailLength = 52f, TailMinLength = 20f, TailDepth = 12f;
    const float TailWaist = .35f;                       // 가운데쯤의 폭 ÷ 밑변 폭 — 작을수록 양쪽 선이 안으로 휘어 날렵
    const float TailBlend = 4f;                         // 몸통과 만나는 모서리를 아주 살짝 둥글림
    const float TailTurnMin = 12f, TailTurnMax = 24f;   // 밑동이 '밑동→끝 직선'에서 몸통 수직 쪽으로 돌아가 있는 각(도) — 클수록 많이 휨
    const int TailTexel = 2;      // 꼬리 그림 배율(가상 px당 텍셀)
    const float TailSnap = 2f;    // 말하는 쪽 위치를 이 간격으로 맞춰 같은 그림을 다시 씀
    const int TailCacheMax = 48;
    static readonly Color Ink = new Color(.025f, .025f, .025f);
    class TailShape { public Texture2D art; public Rect box; }
    static readonly System.Collections.Generic.Dictionary<long, TailShape> tails = new System.Collections.Generic.Dictionary<long, TailShape>();
    static GUIStyle text;

    /// <summary>몸통(왼쪽 위가 원점, 크기 size)에 붙는 꼬리 그림을 굽는다 — 꼬리와 그 둘레의 몸통 가장자리까지 한 장에.
    /// 꼬리 = 가장자리 위의 두 점(밑동에서 양옆으로 TailHalf)에서 끝점까지 가는 2차 베지어 두 줄. 두 줄 다 같은 쪽으로 휘고 가운데가 잘록하다.
    /// 몸통과 합쳐(만나는 모서리만 살짝 둥글림) 테두리는 합쳐진 모양의 바깥 한 줄이다.
    /// 꼬리에서 먼 곳은 투명 — 거기는 몸통이 이미 똑같이 그려져 있다. 꼬리를 못 그리면 null.</summary>
    static TailShape TailArt(Vector2 size, float radius, Vector2 target)
    {
        long key = (((long)size.x * 4096L + (long)size.y) * 16384L + (long)Mathf.RoundToInt(target.x / TailSnap) + 8192L) * 16384L + Mathf.RoundToInt(target.y / TailSnap) + 8192L;
        if (tails.TryGetValue(key, out var hit) && (hit == null || hit.art != null)) return hit;
        if (tails.Count >= TailCacheMax)
        {
            foreach (var old in tails.Values) if (old != null && old.art != null) Object.Destroy(old.art);
            tails.Clear();
        }
        target = new Vector2(Mathf.Round(target.x / TailSnap) * TailSnap, Mathf.Round(target.y / TailSnap) * TailSnap);
        var body = new Rect(0f, 0f, size.x, size.y);
        tails[key] = null;
        if (Distance(body, radius, target) <= 0f) return null;
        // 밑동 = 몸통 가운데 가로줄에서 target에 가장 가까운 점 → target으로 가는 선이 가장자리를 뚫고 나오는 곳
        float cap = Mathf.Min(body.height * .5f, body.width * .5f);
        var inner = new Vector2(Mathf.Clamp(target.x, body.xMin + cap, body.xMax - cap), body.center.y);
        float lo = 0f, hi = 1f;
        for (int n = 0; n < 22; n++) { float mid = (lo + hi) * .5f; if (Distance(body, radius, Vector2.Lerp(inner, target, mid)) < 0f) lo = mid; else hi = mid; }
        Vector2 root = Vector2.Lerp(inner, target, lo), normal = Outward(body, radius, root);
        Vector2 toTarget = target - root; float distance = toTarget.magnitude; if (distance < 14f) return null;
        float length = Mathf.Clamp(distance - 2f, TailMinLength, TailLength);
        // 각도는 '위(0,-1)에서 시계 방향'
        float toward = Mathf.Atan2(toTarget.x, -toTarget.y) * Mathf.Rad2Deg, outward = Mathf.Atan2(normal.x, -normal.y) * Mathf.Rad2Deg;
        // 밑동은 가장자리에 수직인 쪽으로 조금 돌아 나가고(그만큼 휨), 거의 수직으로 나갈 때는 아래쪽으로 기운다
        float lean = Mathf.DeltaAngle(toward, outward); if (Mathf.Abs(lean) < 3f) lean = Mathf.DeltaAngle(toward, 180f);
        float turn = Mathf.Clamp(Mathf.Abs(lean) * .8f, TailTurnMin, TailTurnMax) * Mathf.Sign(lean);
        float startAngle = (toward + turn) * Mathf.Deg2Rad;
        var start = new Vector2(Mathf.Sin(startAngle), -Mathf.Cos(startAngle));   // 밑동이 나가는 방향
        Vector2 tip = root + toTarget / distance * length, middle = root + start * (length * .5f);
        Vector2 along = new Vector2(-normal.y, normal.x), across = new Vector2(-start.y, start.x);
        if (Vector2.Dot(across, along) < 0f) across = -across;
        Vector2 baseA = OnEdge(body, radius, root - along * TailHalf), baseB = OnEdge(body, radius, root + along * TailHalf);
        Vector2 bendA = middle - across * (TailHalf * TailWaist), bendB = middle + across * (TailHalf * TailWaist);
        // 꼬리 윤곽: 밑변 A → 끝 → 밑변 B → 몸통 속으로 닫음
        const int curve = 16; var points = new Vector2[2 * curve + 3];
        for (int i = 0; i <= curve; i++)
        {
            float t = i / (float)curve, u = 1f - t;
            points[i] = u * u * baseA + 2f * u * t * bendA + t * t * tip;
            if (i < curve) points[2 * curve - i] = u * u * baseB + 2f * u * t * bendB + t * t * tip;
        }
        points[2 * curve + 1] = baseB - Outward(body, radius, baseB) * TailDepth;
        points[2 * curve + 2] = baseA - Outward(body, radius, baseA) * TailDepth;

        float stroke = ThoughtBubbleUI.OutlineWidth;
        float margin = TailBlend + stroke + 6f; Vector2 min = points[0], max = points[0];
        foreach (var point in points) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
        int width = Mathf.CeilToInt((max.x - min.x + 2f * margin) * TailTexel), height = Mathf.CeilToInt((max.y - min.y + 2f * margin) * TailTexel);
        var box = new Rect(Mathf.Floor(min.x - margin), Mathf.Floor(min.y - margin), width / (float)TailTexel, height / (float)TailTexel);
        var art = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Speech tail", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        var pixels = new Color32[width * height];
        var clear = new Color32(255, 255, 255, 0);
        float reach = TailBlend + stroke + 4f;   // 꼬리에서 이만큼 떨어지면 몸통 그대로라 안 그린다
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
        {
            // 텍스처의 맨 윗줄이 화면에서도 위
            var p = new Vector2(box.xMin + (x + .5f) / TailTexel, box.yMax - (y + .5f) / TailTexel);
            float inBody = -Distance(body, radius, p);
            if (inBody > stroke + 2f) { pixels[y * width + x] = clear; continue; }   // 몸통 속 — 이미 하얗다
            // 꼬리 윤곽까지의 거리와 안팎(선을 건넌 횟수가 홀수면 안)
            float nearest = float.PositiveInfinity; bool within = false;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Length], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                nearest = Mathf.Min(nearest, (p - (a + ab * t)).sqrMagnitude);
                if ((a.y > p.y) != (b.y > p.y) && p.x < ab.x * (p.y - a.y) / ab.y + a.x) within = !within;
            }
            float inTail = within ? Mathf.Sqrt(nearest) : -Mathf.Sqrt(nearest);   // 꼬리 안쪽이면 +, 바깥이면 −(가상 px)
            if (inTail <= -reach) { pixels[y * width + x] = clear; continue; }
            // 합집합 — 둘이 만나는 모서리만 아주 살짝 둥글린다
            float near = Mathf.Max(TailBlend - Mathf.Abs(inTail - inBody), 0f) / TailBlend;
            float inside = Mathf.Max(inTail, inBody) + near * near * TailBlend * .25f;
            float fill = Mathf.Clamp01(inside * TailTexel + .5f), ink = Mathf.Clamp01((inside + stroke) * TailTexel + .5f);
            float shade = Mathf.Lerp(Ink.r, 1f, ink > 0f ? fill / ink : 0f);
            float mask = Mathf.Clamp01((inTail + reach) / 3f);
            pixels[y * width + x] = new Color(shade, shade, shade, ink * mask);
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
    /// 순서: 검은 몸통(테두리만큼 큼) → 흰 몸통 → 꼬리(몸통과 한 덩어리로 녹인 그림 — 만나는 곳의 테두리를 덮어 한 줄로 잇는다) → 글.</summary>
    public static void Draw(Rect body, Vector2 target, float alpha, string words, int fontSize = ThoughtBubbleUI.TextSize)
    {
        if (Event.current.type != EventType.Repaint || alpha <= 0f) return;
        // 꼬리 그림과 몸통 가장자리가 어긋나지 않게 가상 px에 맞춘다
        body = new Rect(Mathf.Round(body.x), Mathf.Round(body.y), Mathf.Round(body.width), Mathf.Round(body.height));
        float stroke = ThoughtBubbleUI.OutlineWidth, radius = Mathf.Min(Radius, body.height * .5f);
        var old = GUI.color; GUI.color = Color.white;
        RoundRect(new Rect(body.x - stroke, body.y - stroke, body.width + 2f * stroke, body.height + 2f * stroke), new Color(Ink.r, Ink.g, Ink.b, alpha), radius + stroke);
        RoundRect(body, new Color(1f, 1f, 1f, alpha), radius);
        var tail = TailArt(body.size, radius, target - body.position);
        if (tail != null)
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(body.x + tail.box.x, body.y + tail.box.y, tail.box.width, tail.box.height), tail.art, ScaleMode.StretchToFill, true);
        }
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
    // 가장자리 근처의 점을 가장자리 위로 옮긴다
    static Vector2 OnEdge(Rect body, float radius, Vector2 p)
    {
        for (int n = 0; n < 3; n++) p -= Outward(body, radius, p) * Distance(body, radius, p);
        return p;
    }
    static Vector2 Outward(Rect body, float radius, Vector2 p)
    {
        var q = new Vector2(Mathf.Abs(p.x - body.center.x) - (body.width * .5f - radius), Mathf.Abs(p.y - body.center.y) - (body.height * .5f - radius));
        Vector2 n = q.x > 0f && q.y > 0f ? q.normalized : q.x > q.y ? Vector2.right : Vector2.up;
        return new Vector2(n.x * (p.x < body.center.x ? -1f : 1f), n.y * (p.y < body.center.y ? -1f : 1f));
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
