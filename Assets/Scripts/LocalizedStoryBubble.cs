using UnityEngine;

/// <summary>Story characters speak in the shared speech bubble (SpeechBubbleUI); dialogue is always live text.
/// ★2026-11-25 구름(생각)에서 일반 말풍선(말)으로 — 구름은 테이블의 생각에만 쓴다.</summary>
public static class LocalizedStoryBubble
{
    public static void Draw(Rect sourceRect,bool second,bool caterpillar=false,Vector2? speaker=null,float radius=45f)
    {
        string words=second?L.T("내 힘을 줄게...","You can have my power..."):caterpillar?L.T("잘했어...","Well done..."):L.T("날 도와줘서 고마워..","Thank you for helping me..");
        var actual=speaker??new Vector2(sourceRect.xMax+60,sourceRect.center.y+60);
        Say(words,actual,sourceRect.center.x<actual.x,radius);
    }
    /// <summary>아무 대사나 같은 말풍선·글씨로(우주오징어 등). speaker = 화면 좌표(GUI, 위가 0), preferLeft = 말하는 쪽 왼편에 말풍선.</summary>
    public static void Say(string words,Vector2 actual,bool preferLeft,float radius=45f)
        => SpeechBubbleUI.Say(words,actual,preferLeft,radius);
}
