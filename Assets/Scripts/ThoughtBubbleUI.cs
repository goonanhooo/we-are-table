using UnityEngine;

/// <summary>
/// Shared thought-bubble skin: empty PNG body + three original cutscene puffs.
/// Text and keycaps are independent live UI; no words or controls are baked into the art.
/// Resource contract: Resources/ThoughtBubbles/{BodyEmpty,Near,Mid,Tip,Layout}.
/// </summary>
public static class ThoughtBubbleUI
{
    public const float VW=1920f,VH=1080f;
    [System.Serializable] class Part { public string name; public float x,y,w,h; }
    [System.Serializable] class Layout { public Part[] parts; }
    static Texture2D[] textures;
    static Rect[] uvs;
    static Texture2D wide; static Rect wideUv;
    static Matrix4x4 savedMatrix;
    static GUIStyle text;
    static Material outline;
    public const float OutlineWidth = 2.8f;
    static void LoadOutline()
    {
        if(outline!=null)return;
        var shader=Resources.Load<Shader>("ThoughtBubbles/UniformOutline");
        if(shader!=null)outline=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
    }
    static void DrawSkin(Rect rect,Texture2D texture,Rect uv,float alpha)
    {
        LoadOutline();
        if(outline==null){var color=GUI.color;GUI.color=new Color(1,1,1,alpha);GUI.DrawTextureWithTexCoords(rect,texture,uv,true);GUI.color=color;return;}
        outline.SetVector("_StrokeUV",new Vector4(OutlineWidth*uv.width/rect.width,OutlineWidth*uv.height/rect.height,0,0));
        outline.SetFloat("_Opacity",alpha);
        Graphics.DrawTexture(rect,texture,uv,0,0,0,0,Color.white,outline);
    }
    static void Load()
    {
        if(textures!=null)return;
        var data=Resources.Load<TextAsset>("ThoughtBubbles/Layout");
        if(data==null)return;
        var layout=JsonUtility.FromJson<Layout>(data.text);
        textures=new Texture2D[layout.parts.Length];uvs=new Rect[textures.Length];
        for(int i=0;i<textures.Length;i++){var p=layout.parts[i];textures[i]=Resources.Load<Texture2D>("ThoughtBubbles/"+p.name);uvs[i]=new Rect(p.x,p.y,p.w,p.h);}
    }
    public static bool AssetsReady { get { Load();return textures!=null&&textures.Length==4&&textures[0]!=null&&textures[1]!=null&&textures[2]!=null&&textures[3]!=null; } }
    static void LoadWide()
    {
        if(wide!=null)return;
        wide=Resources.Load<Texture2D>("ThoughtBubbles/BodyWide");
        var metadata=Resources.Load<TextAsset>("ThoughtBubbles/WideLayout");
        if(metadata!=null){var p=JsonUtility.FromJson<Part>(metadata.text);wideUv=new Rect(p.x,p.y,p.w,p.h);}
        else wideUv=new Rect(0,0,1,1);
    }
    public static void Prewarm() { Load();LoadWide();LoadOutline(); }
    // One reference width keeps the smaller puffs proportional when a bubble grows.
    const float ReferenceBodyWidth=543f;
    public static float TailScale(Rect bubble)=>bubble.width/ReferenceBodyWidth;
    public static bool WideReady { get { LoadWide();return wide!=null; } }
    public static float WideHeight(float width) { LoadWide();return wide!=null?width*(wideUv.height*wide.height)/(wideUv.width*wide.width):width*.38f; }
    public static Rect WideContent(Rect r)=>new Rect(r.x+r.width*.13f,r.y+r.height*.21f,r.width*.74f,r.height*.59f);
    public static void FittedLabel(Rect rect,string value,GUIStyle style,int maxSize,int minSize=14)
    {
        style.fontSize=maxSize;
        value=L.Text(value);
        var content=new GUIContent(value);
        while(style.fontSize>minSize && style.CalcHeight(content,rect.width)>rect.height)style.fontSize--;
        GUI.Label(rect,content,style);
    }
    public static void DrawWideBubble(Rect rect,float alpha,string body="",int fontSize=26)
    {
        if(Event.current.type!=EventType.Repaint || alpha<=0f)return;
        LoadWide();if(wide==null){DrawBubble(rect,alpha,body,fontSize);return;}
        // Fit uniformly to the new art's native UV aspect. Never stretch the original cloud.
        float width=Mathf.Min(rect.width,rect.height/WideHeight(1));
        var fitted=new Rect(0,0,width,WideHeight(width));fitted.center=rect.center;
        var old=GUI.color;GUI.color=new Color(1,1,1,alpha);
        DrawSkin(fitted,wide,wideUv,alpha);
        if(!string.IsNullOrEmpty(body))
        {
            if(text==null){text=HandUI.Style(fontSize,Color.black,thin:true);text.wordWrap=true;}
            FittedLabel(WideContent(fitted),body,text,fontSize);
        }
        GUI.color=old;
    }
    // ── ★2026-11-25 말풍선 통일: 대사 글자 크기는 하나(TextSize), 구름 크기는 글에 맞춘다 ──
    /// <summary>모든 대사(테이블 생각·캐릭터 말)의 글자 크기(1920×1080 가상 px).</summary>
    public const int TextSize=40;
    static GUIStyle measure;
    static readonly System.Collections.Generic.Dictionary<string,(Vector2 size,string wrapped)> fits=new System.Collections.Generic.Dictionary<string,(Vector2,string)>();
    static GUIStyle Measure(int fontSize)
    {
        if(measure==null){measure=HandUI.Style(fontSize,Color.black,thin:true);measure.wordWrap=false;}
        measure.fontSize=fontSize;return measure;
    }
    /// <summary>글을 lines줄로 가장 고르게 나눈다(가장 긴 줄이 가장 짧아지게). 띄어쓰기가 없는 일본어·중국어는 글자 단위로 나눈다.
    /// size = 나눈 글의 가로·세로(가상 px). OnGUI 안에서만.</summary>
    public static string Balance(string value,int lines,int fontSize,out Vector2 size)
    {
        var style=Measure(fontSize);
        if(string.IsNullOrEmpty(value)){size=Vector2.zero;return value;}
        if(lines<=1||value.Contains("\n")){size=style.CalcSize(new GUIContent(value));return value;}
        bool spaced=value.Contains(" ");string joiner=spaced?" ":"";
        var tokens=new System.Collections.Generic.List<string>();
        if(spaced)tokens.AddRange(value.Split(' '));
        else
        {
            // 띄어쓰기가 없는 글: 중국어는 글자마다 나눌 수 있고, 일본어(가나가 섞인 글)는 낱말 가운데가 끊기지 않게
            // '조사 뒤 + 다음 글자가 한자·가타카나'인 곳에서만 나눈다(예: ところに|行きたい, どうやって|動く).
            bool kana=false;foreach(char c in value)if(c>='\u3040'&&c<='\u30ff'){kana=true;break;}
            for(int i=0;i<value.Length;i++)
            {
                char c=value[i];
                bool glue="…。、，！？!?.,」』）)".IndexOf(c)>=0;   // 줄 첫머리에 오면 안 되는 문장부호는 앞 글자에 붙인다
                bool breakBefore=!kana;
                if(kana&&i>0)
                {
                    char previous=value[i-1];
                    bool word=(c>='\u4e00'&&c<='\u9fff')||(c>='\u30a0'&&c<='\u30ff');
                    breakBefore=word&&"のにへをはがでとてもや、。".IndexOf(previous)>=0;
                }
                if(tokens.Count>0&&(glue||!breakBefore))tokens[tokens.Count-1]+=c;else tokens.Add(c.ToString());
            }
        }
        int n=tokens.Count;lines=Mathf.Min(lines,n);
        if(lines<=1){size=style.CalcSize(new GUIContent(value));return value;}
        var width=new float[n,n];
        for(int i=0;i<n;i++){string run="";for(int j=i;j<n;j++){run=j==i?tokens[j]:run+joiner+tokens[j];width[i,j]=style.CalcSize(new GUIContent(run)).x;}}
        // best[k,i] = 토큰 i부터 끝까지를 k줄로 나눌 때 가장 긴 줄의 최소 폭
        var best=new float[lines+1,n+1];var cut=new int[lines+1,n+1];
        for(int k=0;k<=lines;k++)for(int i=0;i<=n;i++)best[k,i]=float.PositiveInfinity;
        best[0,n]=0;
        for(int k=1;k<=lines;k++)for(int i=n-1;i>=0;i--)for(int j=i;j<n;j++)
        {
            float rest=best[k-1,j+1];if(float.IsPositiveInfinity(rest))continue;
            float worst=Mathf.Max(width[i,j],rest);
            if(worst<best[k,i]){best[k,i]=worst;cut[k,i]=j+1;}
        }
        var text=new System.Text.StringBuilder();int at=0;
        for(int k=lines;k>=1;k--){int next=cut[k,at];if(text.Length>0)text.Append('\n');for(int t=at;t<next;t++){if(t>at)text.Append(joiner);text.Append(tokens[t]);}at=next;}
        string wrapped=text.ToString();size=style.CalcSize(new GUIContent(wrapped));return wrapped;
    }
    /// <summary>글에 맞는 구름 크기. 구름 그림은 가로세로 비율이 정해져 있어서(늘이지 않음) 1~3줄로 나눠 보고
    /// 구름이 가장 작아지는 줄바꿈을 고른다. wrapped = 그 줄바꿈이 들어간 글. OnGUI 안에서만.</summary>
    public static Vector2 FitCloud(string value,out string wrapped,int fontSize=TextSize)
    {
        value=L.Text(value);
        string key=fontSize+"|"+(int)L.Current+"|"+value;
        if(fits.TryGetValue(key,out var hit)){wrapped=hit.wrapped;return hit.size;}
        float ratio=WideHeight(1),bestWidth=float.PositiveInfinity;wrapped=value;
        for(int lines=1;lines<=3;lines++)
        {
            string candidate=Balance(value,lines,fontSize,out var text);
            // 내용 영역 = 구름 폭의 74% × 높이의 59%(WideContent) — 둘 다 들어가는 가장 작은 구름
            float width=Mathf.Max((text.x+10f)/.74f,(text.y+6f)/(.59f*ratio));
            if(width<bestWidth-1f){bestWidth=width;wrapped=candidate;}
        }
        var size=new Vector2(bestWidth,WideHeight(bestWidth));fits[key]=(size,wrapped);return size;
    }
    /// <summary>테이블의 생각 = 구름. rect는 FitCloud가 준 크기, body는 FitCloud가 준 wrapped.</summary>
    public static void DrawThought(Rect rect,float alpha,string body,int fontSize=TextSize)=>DrawWideBubble(rect,alpha,body,fontSize);
    public static float Scale=>Mathf.Min(Screen.width/VW,Screen.height/VH);
    public static void Begin(){savedMatrix=GUI.matrix;float s=Scale;GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-VW*s)*.5f,0,0),Quaternion.identity,Vector3.one*s);}
    public static void End(){GUI.matrix=savedMatrix;}
    public static bool GuiPoint(Camera cam,Vector3 world,out Vector2 gui)
    {
        gui=Vector2.zero;if(cam==null)return false;var sp=cam.WorldToScreenPoint(world);if(sp.z<=0)return false;
        float s=Scale;gui=new Vector2((sp.x-(Screen.width-VW*s)*.5f)/s,(Screen.height-sp.y)/s);return true;
    }
    public static Rect PlaceRect(Vector2 anchor,float w,float h,bool right=true,float dx=110f,float dy=100f)
    {
        var r=right?new Rect(anchor.x+dx,anchor.y-dy-h,w,h):new Rect(anchor.x-dx-w,anchor.y-dy-h,w,h);
        r.x=Mathf.Clamp(r.x,24,VW-w-24);r.y=Mathf.Clamp(r.y,130,VH-h-60);return r;
    }
    public static float EaseOut(float v){float i=1-Mathf.Clamp01(v);return 1-i*i*i;}
    public static Rect ScaleFromCenter(Rect r,float k){var c=r.center;r.width*=k;r.height*=k;r.center=c;return r;}
    static void DrawPart(int index,Rect rect,float alpha)
    {
        if(Event.current.type!=EventType.Repaint||alpha<=0||rect.width<=0||rect.height<=0)return;
        Load();if(textures==null||textures[index]==null)return;
        var old=GUI.color;
        GUI.color=new Color(1,1,1,alpha);
        DrawSkin(rect,textures[index],uvs[index],alpha);GUI.color=old;
    }
    public static void DrawPuff(Vector2 center,float size,float alpha,int variant=0)
    {
        Load();int index=Mathf.Clamp(variant,0,2)+1;
        float ratio=textures!=null&&textures[index]!=null?(uvs[index].height*textures[index].height)/(uvs[index].width*textures[index].width):1;
        // Use the original ink once: size, stroke and fade now share the body's scale.
        DrawPart(index,new Rect(center.x-size*.5f,center.y-size*ratio*.5f,size,size*ratio),alpha);
    }
    public static void DrawBubble(Rect rect,float alpha,string body,int fontSize=34)
    {
        DrawPart(0,rect,alpha);if(string.IsNullOrEmpty(body))return;
        if(text==null){text=HandUI.Style(fontSize,Color.black,thin:true);text.wordWrap=true;}
        var old=GUI.color;GUI.color=new Color(1,1,1,alpha);
        FittedLabel(new Rect(rect.x+rect.width*.16f,rect.y+rect.height*.23f,rect.width*.68f,rect.height*.54f),body,text,fontSize);
        GUI.color=old;
    }
    public static Rect FitTail(Rect bubble,Vector2 target)=>ThoughtTailLayout.Fit(bubble,new Rect(target.x-32,target.y-32,64,64));
    public static Rect FitTail(Rect bubble,Rect targetBounds)=>ThoughtTailLayout.Fit(bubble,targetBounds);
    public static Rect TailPuffRect(Rect bubble,Vector2 target,int index)=>ThoughtTailLayout.Build(bubble,target)[Mathf.Clamp(index,0,2)];
    public static void DrawPointingTail(Rect bubble,Vector2 target,float alpha)
    {
        for(int i=0;i<3;i++){var r=TailPuffRect(bubble,target,i);DrawPuff(r.center,r.width,alpha,i);}
    }
    public static void DrawTail(Rect bubble,Vector2 anchor,float alpha)=>DrawPointingTail(bubble,anchor,alpha);
}
