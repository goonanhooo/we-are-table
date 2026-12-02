using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shared thought-bubble tutorials. Hallway walking tracks every direction for one leg at a time.
/// Newly granted powers require fresh input, the real effect, then key release; completed lessons
/// never return when switching modes. Acquisitions, cutscenes and pause suspend practice.
/// Multiplayer teaches only owned legs, while +/- controls all giraffe legs together.
/// Keep key mappings aligned with TableInput, GiraffeMode and TennisMode.
/// </summary>
public partial class KeyTutorial : MonoBehaviour
{
    [Header("표지판")]
    [Tooltip("월드 캔버스 표지판 프리팹(KeyTutorialBoard)")] public GameObject boardPrefab;
    [Tooltip("표지판을 테이블 왼쪽(화면 기준)에 둘지")] public bool leftSide = true;
    [Tooltip("★v7 표지판 안쪽 가장자리와 테이블 화면점 사이 간격(화면 너비 비율) — v8: 0.04→0.10(책상에서 더 떨어뜨림)")] public float boardGapVp = 0.10f;
    [Tooltip("★v7 표지판 아래 가장자리가 테이블 화면점보다 위로 떨어진 거리(화면 높이 비율)")] public float boardUpVp = 0.12f;
    [Tooltip("★v8 원근감: 테이블 쪽(화면 안쪽) 가장자리를 이 각도만큼 뒤로 돌려 그쪽이 살짝 좁아 보이게(가운데 소실점 느낌). 0 = 화면과 완전 평행")] public float boardYawDeg = 16f;
    [Tooltip("★v7 표지판을 카메라 앞 이 거리(m)에 둔다 — 화면과 평행·화면 고정(상상 말풍선처럼)")] public float boardDepth = 4f;
    [Tooltip("표지판이 화면 너비에서 차지할 비율(★v7c 0.32→0.16, 사용자: 절반으로)")] public float screenWidthFraction = 0.16f;
    [Tooltip("종이 투명도(0~1)")] public float paperAlpha = 0.74f;
    [Tooltip("둥실거림 진폭(화면 높이 비율)/속도")] public float bobAmpVp = 0.004f, bobSpeed = 1.3f;
    [Tooltip("조작 가능해진 뒤 이만큼 있다가 등장")] public float appearDelay = 0.7f;
    public float fadeSeconds = 0.35f;
    public float boardFadeSeconds = 0.5f;
    [HideInInspector] public float infoSeconds = 12f; // Legacy serialized field; power practice never expires.
    [Tooltip("(프리팹에 TitleTab이 없을 때의 폴백 IMGUI 칩) 제목 글씨 크기(화면 높이 비율) / 안내 줄 크기")] public float titleSizeVp = 0.026f, noteSizeVp = 0.019f;
    [Tooltip("아래 안내 판(다리 색 안내) 유지 시간")] public float noteSeconds = 9f;
    [Tooltip("★2026-10-30 걷기 안내(다리 하나) 유지 시간 — 네 방향을 다 눌러 보지 않아도 이만큼 지나면 다음으로")] public float moveLessonSeconds = 4f;
    [Tooltip("★2026-11-25 능력 키 안내(한 단계) 유지 시간 — 안 써 봐도 이만큼 지나면 다음으로")] public float powerLessonSeconds = 4f;
    [Tooltip("★v9b 제목/안내 판 글씨의 화면상 최소 크기(px) — 창이 작아 표지판이 작아지면 판만 키워 읽히게")] public float titleMinPx = 20f, noteMinPx = 14f;
    [Tooltip("★v9b 판의 최대 폭(표지판 폭의 배수) — 넘으면 글씨를 줄임 / 글자 양옆 여백(표지판 px)")] public float tabMaxWidthMul = 1.0f, noteMaxWidthMul = 1.3f, tabPadX = 56f;
    [Header("키 말풍선(★2026-11-25 — 글 없이 키만, 꼬리가 다리를 가리키는 동그란 말풍선)")]
    [Tooltip("동그란 말풍선 그림(Guide/Space/BubbleRound.png — 우주 씬과 같은 것)")] public Texture2D keyBubble;
    [Tooltip("키캡 한 변 / 키 사이 간격(1920×1080 가상 px)")] public float keySize = 52f, keyGap = 8f;
    [Tooltip("키 묶음과 말풍선 테두리 사이 여백(가상 px)")] public float keyBubblePadding = 22f;
    [Header("그룹 켜기")]
    public bool showMove = true, showPoseReset = true, showGiraffe = true, showIce = true, showTennis = true, showSquid = true;
    [HideInInspector] public bool showStretch = true; // Legacy field; showGiraffe controls the complete practice sequence.
    [Tooltip("첫 튜토리얼에서 걷기 키를 처음 누르면 다리 색 표시를 켜고 설정 안내(PlayerPrefs로 1회)")] public bool legColorTutorial = true;

    // ── 키 배열(TableInput.Map과 동일) ──
    static readonly Key[][] Map = {
        new[] { Key.W, Key.S, Key.A, Key.D, Key.E, Key.Q },
        new[] { Key.T, Key.G, Key.F, Key.H, Key.Y, Key.R },
        new[] { Key.I, Key.K, Key.J, Key.L, Key.O, Key.U },
        new[] { Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.RightBracket, Key.P },
    };
    static readonly Key[] GrabKeys = { Key.E, Key.Y, Key.O, Key.RightBracket };
    static readonly Key[] ReleaseKeys = { Key.Q, Key.R, Key.U, Key.P };
    const string LegColorPref = "tut.legcolor.done", FlipPref = "tut.flip.done", MovePref = "tut.move.done";   // ★v7 걷기 16키는 한 번 다 누르면 다시는 안 뜸(능력 튜토리얼엔 능력 키만)

    static string LabelOf(Key k)
    {
        switch (k)
        {
            case Key.UpArrow: return "↑"; case Key.DownArrow: return "↓"; case Key.LeftArrow: return "←"; case Key.RightArrow: return "→";
            case Key.RightBracket: return "]"; case Key.LeftBracket: return "["; case Key.Minus: return "−"; case Key.Equals: return "+";
            case Key.Period: return "."; case Key.Slash: return "/"; case Key.Comma: return ","; case Key.RightShift: return "Shift";
            case Key.Digit1: return "1"; case Key.Digit2: return "2"; case Key.Digit3: return "3"; case Key.Digit4: return "4"; case Key.Digit5: return "5";
            case Key.Enter: return "Enter"; case Key.Semicolon: return ";"; case Key.Quote: return "'"; case Key.Backslash: return "\\"; case Key.LeftShift: return "Shift"; case Key.Space: return "";
            default: return k.ToString();
        }
    }
    static bool IsArrow(Key k) => k == Key.UpArrow || k == Key.DownArrow || k == Key.LeftArrow || k == Key.RightArrow;

    class Cap
    {
        public Key key; public string group; public GameObject go; public CanvasGroup cg; public RectTransform rt;
        public float alpha; public bool done; public float doneT, alphaAtDone;
        public Color tint; public bool hasTint;
        public bool passive;   // ★v9 참고용 키캡(눌러도 레슨이 끝나지 않음 — 예: 늘리기 레슨에 같이 뜨는 '2 = 끄기')
        public int practiceAction = -1;
    }

    /// <summary>★v9 레슨 = 표지판에 한 번에 하나만 뜨는 안내 단위. 목록 순서 = 우선순위.</summary>
    class Lesson
    {
        public string id;                    // 키캡 그룹 이름과 같음
        public System.Func<bool> eligible;   // 지금 띄울 수 있는가(이 씬에서 받은 능력 + 현재 상태)
        public System.Func<bool> achieved;   // 상태로 본 완료 — 키를 직접 안 눌러도(방향키·게스트 RPC·컷씬) 인정
        public System.Func<string> hint;     // 제목 칩 문구(레슨이 시작될 때 1회 평가)
        public System.Action fill, onStart, onFinish;
        public float expire;                 // >0: 보인 시간이 이만큼 지나면 스스로 끝남(정보성 안내)
        public bool started, finished; public float visibleT; public string hintText = "";
        public string power;
        public int ownerLeg = -1;
        public PowerPracticeProgress practice;
        public System.Func<int,bool> held, effect;
        public System.Action<int> beginAction;
        public System.Func<bool> skipIf;
        public System.Func<int,bool> releaseEffect;
    }

    static readonly string[] LegNameKr = LegLayout.NamesKr, LegNameEn = LegLayout.NamesEn;
    static readonly int[] MoveOrder = { 0, 1, 2, 3 }; // Back-left, back-right, front-left, front-right.
    static readonly string[] Abilities = { "giraffe", "ice", "tennis", "squid" };

    readonly List<Cap> caps = new List<Cap>();
    readonly List<Lesson> lessons = new List<Lesson>();
    readonly HashSet<string> granted = new HashSet<string>();   // 이 씬에서 새로 받은 능력
    readonly HashSet<string> seenOff = new HashSet<string>();   // 이 씬에서 '없던' 적이 있는 능력(→ 이후 생기면 부여로 침)
    readonly bool[] legMine = new bool[4];   // 조작이 처음 가능해졌을 때 내 다리였던 것(이후 입력 소스가 바뀌어도 고정)
    bool legsCaptured, moveDone;
    Lesson cur; string visibleGroup, titleText = "", noteText = ""; float noteUntil = -1f;

    ArticulationBody root; TableInput ti; NetLegLink link; GiraffeMode giraffe; IcePower ice; TennisMode tennis; SquidMode squid; ArtSceneReset asr; LegColorXray xray;
    CameraFollow camFollow; bool menuScene; float readyT = -1f; bool legColorShown;
    GameObject board; CanvasGroup boardGroup; Transform keysRoot; GameObject template, templateEnter, templateShift; Text title, note; Font arrowFont;
    bool thoughtWant; float thoughtAlpha;
    float bobPhase; Vector3 baseScale; Vector2 boardPx; Image paper; Rect boardVp = new Rect(0.1f, 0.5f, 0.16f, 0.12f);
    RectTransform titleTab, noteTab; Text titleTabText, noteTabText; int titleFont0, noteFont0; string titleShown, noteShown;

    HallwayStage hallway;
    float hallwayAlpha;
    readonly int[] hallwayKeyMasks = new int[4];
    readonly float[] hallwayAllPressedAt = { -1f, -1f, -1f, -1f };
    /// <summary>[검증용] 지금 그린 키 말풍선의 원 중심·반지름과 꼬리가 가리키는 점(가상 px).</summary>
    public Vector2 KeyBubbleCenter { get; private set; }
    public float KeyBubbleRadius { get; private set; }
    public Vector2 KeyBubbleTarget { get; private set; }
    public int HallwayKeyMask(int leg) => leg >= 0 && leg < 4 ? hallwayKeyMasks[leg] : 0;
    MeshRenderer[] hallwayTableMeshes;

    void Awake() { AbilityComponents.Ensure(gameObject); }

    void Start()
    {
        ThoughtBubbleUI.Prewarm();
        foreach (var ab in transform.root.GetComponentsInChildren<ArticulationBody>(true)) if (ab.isRoot) { root = ab; break; }
        if (GetComponent<AbilityHud>() == null) gameObject.AddComponent<AbilityHud>();
        ti = TableInput.Of(this);
        hallway = Object.FindAnyObjectByType<HallwayStage>();
        hallwayTableMeshes = transform.root.GetComponentsInChildren<MeshRenderer>(true);
        link = transform.root.GetComponentInChildren<NetLegLink>(true);
        giraffe = transform.root.GetComponentInChildren<GiraffeMode>(true);
        ice = transform.root.GetComponentInChildren<IcePower>(true);
        tennis = transform.root.GetComponentInChildren<TennisMode>(true);
        squid = transform.root.GetComponentInChildren<SquidMode>(true);
        asr = transform.root.GetComponentInChildren<ArtSceneReset>(true);
        xray = transform.root.GetComponentInChildren<LegColorXray>(true);
        menuScene = Object.FindAnyObjectByType<StartScreenMenu>() != null || Object.FindAnyObjectByType<NewStartScreenUI>() != null;
        // The opening hallway always teaches its controls, even after an earlier completed run.
        moveDone = hallway == null && PlayerPrefs.GetInt(MovePref, 0) == 1;
        if (hallway != null && xray != null && !CheatMode.Active) xray.SetTutorialMask(0);
        bobPhase = Random.value * 6.28f;
        if (boardPrefab == null) boardPrefab = Resources.Load<GameObject>("KeyTutorialBoard");
        if (!menuScene && boardPrefab != null)
        {
            board = Instantiate(boardPrefab); board.name = "KeyTutorialBoard";
            boardGroup = board.GetComponent<CanvasGroup>(); if (boardGroup == null) boardGroup = board.AddComponent<CanvasGroup>();
            boardGroup.alpha = 0f;
            var kt = board.transform.Find("Keys"); keysRoot = kt != null ? kt : board.transform;
            var tp = board.transform.Find("KeyTemplate"); template = tp != null ? tp.gameObject : null;
            var te = board.transform.Find("KeyTemplate_Enter"); templateEnter = te != null ? te.gameObject : template;
            var ts = board.transform.Find("KeyTemplate_Shift"); templateShift = ts != null ? ts.gameObject : template;
            baseScale = board.transform.localScale; boardPx = board.GetComponent<RectTransform>().sizeDelta;
            var pp = board.transform.Find("Paper"); paper = pp != null ? pp.GetComponent<Image>() : null;
            if (paper != null) { var pc = paper.color; pc.a = paperAlpha; paper.color = pc; }
            // ★v9 표지판 안 제목/안내 글씨는 비움(화면 너비 0.16짜리 표지판에선 6px라 안 읽힘) — OnGUI 손글씨 칩이 대신함
            var tt = board.transform.Find("Title"); title = tt != null ? tt.GetComponent<Text>() : null; if (title != null) title.text = "";
            var nt = board.transform.Find("Note"); note = nt != null ? nt.GetComponent<Text>() : null; if (note != null) note.text = "";
            // ★v9b 자판 스타일 제목/안내 판(있으면 IMGUI 칩 대신 사용) — 종이와 같은 투명도
            titleTab = board.transform.Find("TitleTab") as RectTransform; noteTab = board.transform.Find("NoteTab") as RectTransform;
            if (titleTab != null) { titleTabText = titleTab.GetComponentInChildren<Text>(true); titleFont0 = titleTabText != null ? titleTabText.fontSize : 124; SetAlpha(titleTab.GetComponent<Image>(), paperAlpha); titleTab.gameObject.SetActive(false); }
            if (noteTab != null) { noteTabText = noteTab.GetComponentInChildren<Text>(true); noteFont0 = noteTabText != null ? noteTabText.fontSize : 84; SetAlpha(noteTab.GetComponent<Image>(), paperAlpha); noteTab.gameObject.SetActive(false); }
            var canvas = board.GetComponent<Canvas>(); if (canvas != null) { canvas.worldCamera = Camera.main; canvas.enabled = false; } // Layout registry only; live tutorial draws inside the shared thought bubble.
            arrowFont = Resources.Load<Font>("Fonts/NanumGothic-Regular");
            board.SetActive(false);
            BuildLessons();
        }
        else if (!menuScene) Debug.LogWarning("[KeyTutorial] boardPrefab 없음 — 튜토리얼 표지판 생략");
    }

    void OnDestroy() { if (board != null) Destroy(board); }

    // ───────────────────────── 능력 부여 추적 ─────────────────────────
    /// <summary>지금 이 능력을 '갖고' 있는가(켜짐 여부와 무관).</summary>
    bool Has(string id)
    {
        switch (id)
        {
            case "giraffe": return giraffe != null && !giraffe.locked;
            case "ice": return ice != null && ice.unlocked;
            case "tennis": return tennis != null && (tennis.unlocked || tennis.active);
            case "squid": return squid != null && (squid.unlocked || squid.active) && !squid.thrustLocked;
        }
        return false;
    }
    /// <summary>씬 시작 때 없던 능력이 생기면 '이 씬에서 받음'. 시작부터 갖고 있던 능력(예: 동굴의 기린)은 해당 없음 → 다시 가르치지 않는다.
    /// 첫 Update는 모든 Start(스테이지 스크립트의 잠금 설정) 뒤라 기준이 안전하다.</summary>
    bool cheatPowersSuppressed;
    public void SuppressCheatPowerTutorials() { cheatPowersSuppressed=true;granted.Clear();seenOff.Clear(); }
    void TrackGrants() { if(cheatPowersSuppressed)return; foreach (var id in Abilities) { if (!Has(id)) seenOff.Add(id); else if (seenOff.Contains(id)) granted.Add(id); } }
    /// <summary>스폰 지점이 시작과 동시에 쥐여 준 능력(SpawnPointGrant) — 잠김→풀림 전환이 없으므로 직접 알림.</summary>
    public void NotifyGranted(string id) { if(!CheatMode.Active && !cheatPowersSuppressed)granted.Add(id); }
    bool Got(string id) => !cheatPowersSuppressed && granted.Contains(id) && Has(id);
    bool SquidOn => squid != null && squid.active;   // 우주오징어 중엔 기린·얼음 금지(상호 배타) → 그 레슨도 쉼

    // ───────────────────────── 레슨 목록(순서 = 우선순위) ─────────────────────────
    Lesson AddLesson(string id, System.Func<bool> eligible, System.Func<bool> achieved, System.Func<string> hint, System.Action fill)
    {
        var l = new Lesson { id = id, eligible = eligible, achieved = achieved, hint = hint, fill = fill };
        lessons.Add(l); return l;
    }

    void BuildLessons()
    {
        BuildPowerLessons();

        // 걷기: 복도 입장마다 다리 하나씩 안내. 다른 맵에서는 완료 기록을 존중. 무중력에서는 쉼.
        for (int leg = 0; leg < 4; leg++)
        {
            int i = MoveOrder[leg]; string id = "move" + i;
            var l = AddLesson(id,
                () => showMove && !moveDone && legMine[i] && !SquidOn,
                () => MoveAchieved(id, i),   // 방향키·보조키·게스트 RPC 모두 '그 다리 입력'
                () => L.F("걷기: {0}", "Walk: {0}", LegLayout.Name(i)),
                () =>
                {
                    for (int k = 0; k < 4; k++) Add(Map[i][k], id, LegPalette.BySlot[i], true);   // 자판 그림에 없는 키(방향키)는 자동 생략
                    foreach (var lc in transform.root.GetComponentsInChildren<ArtLegController>(true))
                    {
                        if ((int)lc.controlSet != i) continue;
                        var alts = new[] { lc.altUp, lc.altDown, lc.altLeft, lc.altRight };
                        for (int k = 0; k < 4; k++) if (alts[k] != Key.None) Add(alts[k], id, LegPalette.BySlot[i], true);
                    }
                });
            l.expire = moveLessonSeconds;
            l.onFinish = () =>
            {
                if (hallway == null) OnFirstWalk();
                for (int k = 0; k < 4; k++) if (legMine[k] && !LessonById("move" + k).finished) return;
                moveDone = true; PlayerPrefs.SetInt(MovePref, 1); PlayerPrefs.Save();
                if (hallway != null)
                {
                    if (xray != null) { xray.SetTutorialMask(-1); xray.SetOn(true); }
                    legColorShown = true; PlayerPrefs.SetInt(LegColorPref, 1); PlayerPrefs.Save();   // (걷기 완료 안내 말풍선은 없앰 — ★2026-11-25)
                }
            };
        }
    }

    bool MoveAchieved(string id, int leg)
    {
        if (ti == null) return false;
        int mask = ti.GetDirectionMask((LegControlSet)leg);
        bool held = mask != 0;
        if (hallway == null) return held;
        // Only the visible leg accumulates input; other legs and paused/hidden lessons cannot skip ahead.
        if (cur == null || cur.id != id || thoughtWant || hallwayAlpha < .5f) return false;
        hallwayKeyMasks[leg] |= mask;
        if (hallwayKeyMasks[leg] != 15) return false;
        if (hallwayAllPressedAt[leg] < 0f) hallwayAllPressedAt[leg] = Time.time;
        return !held && Time.time - hallwayAllPressedAt[leg] >= .35f;
    }

    Lesson LessonById(string id) { foreach (var l in lessons) if (l.id == id) return l; return null; }
    void StartLesson(Lesson l) { l.started = true; l.onStart?.Invoke(); l.hintText = l.hint != null ? l.hint() : ""; l.fill?.Invoke(); }
    void Finish(Lesson l) { if (l.finished) return; l.finished = true; DismissGroup(l.id); l.onFinish?.Invoke(); }

    /// <summary>이 다리(키셋)가 이 클라이언트의 것인가.</summary>
    bool Mine(int set)
    {
        var nm = Unity.Netcode.NetworkManager.Singleton;
        if (nm != null && nm.IsListening && link != null && link.IsSpawned)
        {
            long o = link.OwnerOf(set);
            // Phone-owned legs (-3) are simulated and taught on the host screen too.
            return nm.IsServer ? (o == -1 || o == -2 || o == -3) : link.IsMine(set);
        }
        return ti == null || ti.IsLocal((LegControlSet)set)
            || (PhoneControllerBridge.WebPlayActive && PhoneControllerBridge.Instance != null && PhoneControllerBridge.Instance.HasPlayer(set));
    }

    /// <summary>지금 조작 가능한 상태(컷씬/일시정지/동결 아님).</summary>
    bool Controllable()
    {
        if (menuScene || Time.timeScale == 0f) return false;
        if (hallway != null && !hallway.IntroFinished) return false;
        var abilityHud=GetComponent<AbilityHud>();
        if (abilityHud!=null && abilityHud.IsPresenting) return false;
        if (root != null && root.immovable) return false;
        var cam = Camera.main; if (cam == null) return false;
        if (camFollow == null) camFollow = cam.GetComponent<CameraFollow>();
        if (camFollow != null && !camFollow.enabled) return false;
        if (LetterOverlay.IsOpen) return false;
        return true;
    }

    bool HasCap(string group) { if (group == null) return false; foreach (var c in caps) if (c.group == group && !c.done) return true; return false; }
    void DismissGroup(string group) { foreach (var c in caps) if (c.group == group && !c.done) { c.done = true; c.doneT = Time.time; c.alphaAtDone = c.alpha; } }

    void Update()
    {
        if (menuScene || board == null) return;
        // Paused game time cannot advance a fade. Hide immediately and retain lesson progress.
        if (CheatMode.Active || Time.timeScale <= 0f || PauseMenu.InputBlocked || LetterOverlay.IsOpen || (GetComponent<AbilityHud>()?.IsPresenting ?? false))
        {
            if (CheatMode.Active && xray != null) xray.SetTutorialMask(-1);
            if (boardGroup != null) boardGroup.alpha = 0f;
            board.SetActive(false);
            thoughtAlpha = hallwayAlpha = 0f;
            readyT = -1f;
            cur?.practice?.Suspend();
            return;
        }
        TrackGrants();
        bool ok = Controllable();
        if (!ok) { readyT = -1f; cur?.practice?.Suspend(); } else if (readyT < 0f) readyT = Time.time;
        float dt = Time.deltaTime;
        bool ready = ok && Time.time - readyT >= appearDelay;
        if (ready && !legsCaptured) { legsCaptured = true; for (int i = 0; i < 4; i++) legMine[i] = Mine(i); }

        // ① 시작된 레슨의 완료(상태)·만료 — 가려져 있는 레슨도 포함(조용히 끝남)
        //    능력 안내(practice)도 써 보지 않은 채 expire가 지나면 넘어간다(★2026-11-25)
        if (ok) foreach (var l in lessons)
            if (l.started && !l.finished && ((l.practice == null && l.achieved != null && l.achieved()) || (l.expire > 0f && l.visibleT >= l.expire))) Finish(l);

        // ② 지금 차례인 레슨 = 목록 순서에서 '안 끝났고 띄울 수 있는' 첫 번째. 새 레슨은 조작 가능 + appearDelay 뒤에만 시작
        if (ok)
        {
            cur = null;
            foreach (var l in lessons)
            {
                if (l.finished || !l.eligible()) continue;
                if (!l.started && !ready) continue;
                // Optional setup is skipped once, so switching powers later cannot revive it.
                if (!l.started && l.skipIf != null && l.skipIf()) { Finish(l); continue; }
                cur = l; break;
            }
            if (cur != null && !cur.started) StartLesson(cur);
        }

        // ★2026-11-01 스페이스: 복도 걷기 안내(남은 다리 전부)를 한 번에 끝냄
        if (ok && hallway != null && !moveDone && cur != null && cur.id.StartsWith("move") && SkipHint.Pressed())
            foreach (var l in lessons) if (l.id.StartsWith("move") && !l.finished) Finish(l);

        if (hallway != null && hallway.IntroFinished && xray != null && !moveDone)
            xray.SetTutorialMask(cur != null && cur.id.StartsWith("move") ? 1 << (cur.id[cur.id.Length-1]-'0') : 0);

        // ③ 뒤집힘 → 키 말풍선에 '1' 키캡만(★2026-11-25 글 없앰 — 바로서기를 다 썼으면 'F1'). 벽 등반·우주는 ArtSceneReset.FlipPromptActive가 false. 뒤집힌 동안 다른 레슨은 숨음
        bool flip = showPoseReset && ok && asr != null && asr.FlipPromptActive;
        bool canReset = ArtSceneReset.Unlimited || (asr != null && asr.PoseResetsLeft > 0);
        if (flip) flipKey = canReset ? "1" : "F1";
        thoughtWant = flip;
        if (flip && canReset && !HasCap("pose")) Add(Key.Digit1, "pose", Color.white, false);
        if (!flip && HasCap("pose")) DismissGroup("pose");   // 스스로 일어났거나 상황 종료 → 지움

        visibleGroup = flip ? "pose" : (cur != null ? cur.id : null);
        if (ok && cur != null && visibleGroup == cur.id) cur.visibleT += dt;
        if (cur != null && cur.practice != null && !cur.finished)
        {
            if (ok && !flip && boardGroup.alpha > .5f && cur.visibleT > .2f)
            {
                int action = cur.practice.Stage;
                if (cur.practice.Tick(dt,cur.held(action),cur.effect(action),cur.releaseEffect==null||cur.releaseEffect(action)))
                {if(cur.practice.Complete)Finish(cur);else {cur.visibleT=0f;cur.beginAction?.Invoke(cur.practice.Stage);}}   // 다음 단계도 같은 시간만큼 보여 줌
            }
            else cur.practice.Suspend();
        }
        titleText = "";   // 글 없이 키만(★2026-11-25)

        // ④ 키캡: 보이는 그룹만 알파 1(나머지는 숨음), 직접 누르면 그 레슨 완료
        var kb = Keyboard.current; string pressedGroup = null;
        for (int i = caps.Count - 1; i >= 0; i--)
        {
            var c = caps[i];
            if (!c.done)
            {
                bool vis = c.group == visibleGroup;
                c.alpha = Mathf.MoveTowards(c.alpha, vis ? 1f : 0f, dt / fadeSeconds);
                if (vis && ok && !(hallway != null && c.group.StartsWith("move")) && !c.passive && kb != null && kb[c.key].wasPressedThisFrame) pressedGroup = c.group;
                if (c.cg != null) { c.cg.alpha = c.alpha; c.rt.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, c.alpha); }
            }
            else
            {
                float e = Mathf.Clamp01((Time.time - c.doneT) / fadeSeconds);
                if (c.cg != null) { c.cg.alpha = c.alphaAtDone * (1f - e); c.rt.localScale = Vector3.one * (1f + 0.35f * e); }   // 숨어 있던 키캡은 번쩍이지 않고 조용히 사라짐
                if (e >= 1f) { if (c.go != null) Destroy(c.go); caps.RemoveAt(i); }
            }
        }
        if (pressedGroup == "pose") DismissGroup("pose");
        else if (pressedGroup != null)
        {
            var l = LessonById(pressedGroup);
            // A key press is an attempt: attaching/releasing/stretching must actually succeed.
            if (l != null && l.practice == null && (l.achieved == null || l.achieved())) Finish(l);
        }

        // 제목/안내 판 내용(자판 스타일, 표지판 캔버스 소속 → 표지판과 함께 기울고 페이드)
        SetTab(titleTab, titleTabText, titleText, titleFont0, tabMaxWidthMul, ref titleShown);
        SetTab(noteTab, noteTabText, Time.time < noteUntil ? noteText : "", noteFont0, noteMaxWidthMul, ref noteShown);

        // ⑤ 표지판 전체 페이드(조작 가능 && 보이는 그룹에 키캡 있음)
        bool hallwayMove = hallway != null && cur != null && cur.id.StartsWith("move");
        bool want = ok && HasCap(visibleGroup) && !(hallwayMove && !flip);
        if (want && !board.activeSelf) { board.SetActive(true); PoseBoard(); }
        if (board.activeSelf)
        {
            boardGroup.alpha = Mathf.MoveTowards(boardGroup.alpha, want ? 1f : 0f, dt / boardFadeSeconds);
            if (!want && boardGroup.alpha <= 0f) board.SetActive(false);
        }
        bool hallwayWant = hallway != null && hallway.IntroFinished && !hallway.IsFalling && !flip && ok && hallwayMove;
        hallwayAlpha = Mathf.MoveTowards(hallwayAlpha, hallwayWant ? 1f : 0f, dt / boardFadeSeconds);
        // 말풍선 페이드(그리기는 OnGUI)
        thoughtAlpha = Mathf.MoveTowards(thoughtAlpha, thoughtWant && ok ? 1f : 0f, dt / boardFadeSeconds);
    }

    /// <summary>첫 튜토리얼: 다리를 처음 움직이면 다리 색 표시를 켜고 설정 안내(1회, PlayerPrefs).</summary>
    void OnFirstWalk()
    {
        if (!legColorTutorial || legColorShown || PlayerPrefs.GetInt(LegColorPref, 0) == 1) return;
        legColorShown = true; PlayerPrefs.SetInt(LegColorPref, 1); PlayerPrefs.Save();
        if (xray != null && !PlayerPrefs.HasKey(LegColorXray.PreferenceKey)) xray.SetOn(true);
        if (hallway != null) return;
        noteText = L.T("다리마다 자기 색이 켜졌어요 (키 색과 같아요)\nESC 설정에서 끌 수 있어요", "each leg now shows its color (same as the keys)\nturn it off in ESC settings");
        noteUntil = Time.time + noteSeconds;
    }

    static void SetAlpha(Image im, float a) { if (im == null) return; var c = im.color; c.a = a; im.color = c; }

    /// <summary>★v9b 자판 스타일 판에 글자를 넣고 폭을 글자에 맞춘다(최대 폭을 넘으면 글씨를 줄임). 빈 문자열이면 판을 숨김.</summary>
    void SetTab(RectTransform tab, Text txt, string s, int font0, float maxWidthMul, ref string shown)
    {
        if (tab == null || txt == null) return;
        if (string.IsNullOrEmpty(s)) { if (tab.gameObject.activeSelf) tab.gameObject.SetActive(false); shown = null; return; }
        if (!tab.gameObject.activeSelf) tab.gameObject.SetActive(true);
        if (shown == s) return; shown = s;
        txt.font = LocaleFonts.Body; txt.text = s; txt.fontSize = font0;
        float inner = Mathf.Max(200f, boardPx.x * maxWidthMul - tabPadX * 2f - 23f), pw = txt.preferredWidth;
        if (pw > inner) { txt.fontSize = Mathf.Max(24, Mathf.FloorToInt(font0 * inner / pw)); pw = txt.preferredWidth; }
        tab.sizeDelta = new Vector2(pw + tabPadX * 2f + 23f, tab.sizeDelta.y);   // 23 = 판 스프라이트의 좌(8)+우(15) 여백
    }

    // ───────────────────────── IMGUI: (폴백) 제목 칩 · 안내 줄 / 뒤집힘 말풍선 ─────────────────────────
    readonly Dictionary<int, GUIStyle> chipStyles = new Dictionary<int, GUIStyle>();
    GUIStyle ChipStyle(int size) { if (!chipStyles.TryGetValue(size, out var st) || st == null) { st = HandUI.Style(size, HandUI.Ink); chipStyles[size] = st; } return st; }

    /// <summary>표지판 위(above)/아래에 흰 종이 칩 + 손글씨. 표지판 화면 사각형(boardVp)은 PoseBoard가 갱신.</summary>
    void DrawChip(string text, bool above, float sizeVp, float alpha)
    {
        int fs = Mathf.Clamp(Mathf.RoundToInt(Screen.height * sizeVp), 13, 46);
        var st = ChipStyle(fs);
        Vector2 ts = st.CalcSize(new GUIContent(text));
        float w = ts.x + fs * 1.5f, h = ts.y + fs * 0.45f, gap = fs * 0.3f;
        float cx = (boardVp.x + boardVp.width * 0.5f) * Screen.width;
        float yTop = (1f - (boardVp.y + boardVp.height)) * Screen.height, yBot = (1f - boardVp.y) * Screen.height;
        float y = above ? yTop - h - gap : yBot + gap;
        if (above && y < 6f) y = yBot + gap;
        var r = new Rect(Mathf.Clamp(cx - w * 0.5f, 6f, Mathf.Max(6f, Screen.width - w - 6f)), y, w, h);
        UiKit.Fill(new Rect(r.x + r.width * 0.018f, r.y + r.height * 0.06f, r.width * 0.964f, r.height * 0.88f), new Color(1f, 1f, 1f, 0.9f * alpha));
        var prev = GUI.color; GUI.color = new Color(1f, 1f, 1f, alpha);
        if (HandUI.BoxWide != null) GUI.DrawTexture(r, HandUI.BoxWide, ScaleMode.StretchToFill);
        GUI.Label(r, text, st);
        GUI.color = prev;
    }

    string flipKey = "1";

    void OnGUI()
    {
        if (CheatMode.Active || menuScene || root == null || Time.timeScale <= 0f || LetterOverlay.IsOpen || Event.current.type != EventType.Repaint) return;
        bool move = cur != null && !cur.finished && cur.id.StartsWith("move");
        if (hallway != null && move && !moveDone && hallwayAlpha > .5f) SkipHint.Draw();
        var cam = Camera.main; if (cam == null) return;
        bool boardOn = board != null && board.activeSelf && boardGroup != null && boardGroup.alpha > 0.01f;

        // 지금 보여 줄 키 묶음 하나(글 없음): 뒤집힘 → 걷기 → 능력 순
        float alpha; view.Clear(); viewCross = false; viewLeg = -1; string group;
        if (thoughtAlpha > 0.001f)
        {
            alpha = thoughtAlpha; group = "flip";
            view.Add(new KeyView { label = flipKey, pressed = Held(flipKey == "1" ? Key.Digit1 : Key.F1) });
        }
        else if (move && (hallway != null ? hallway.IntroFinished && hallwayAlpha > 0.001f : boardOn))
        {
            alpha = hallway != null ? hallwayAlpha : boardGroup.alpha; group = cur.id;
            BuildMoveView(cur.id[cur.id.Length - 1] - '0');
        }
        else if (cur != null && !cur.finished && cur.practice != null && boardOn)
        {
            alpha = boardGroup.alpha; group = cur.id;
            BuildPowerView();
        }
        else return;
        if (view.Count == 0 || alpha <= 0.001f) return;
        UiKit.ApplyKoreanFont();
        DrawKeyBubble(cam, group, alpha);
    }

    // ───────────────────────── 키 말풍선(★2026-11-25) ─────────────────────────
    // 글 없이 키캡만 든 동그란 말풍선(우주 씬의 BubbleRound). 꼬리는 그 키가 움직이는 다리(없으면 테이블)를 가리킨다.
    struct KeyView { public string label; public Color tint; public bool hasTint, pressed, lit, done, dim; }
    readonly List<KeyView> view = new List<KeyView>();
    bool viewCross; int viewLeg;
    string bubbleGroup; Vector2 bubbleCenter;
    static bool Held(Key key) => Keyboard.current != null && Keyboard.current[key].isPressed;
    static string CapLabel(Key key) { string s = LabelOf(key); return s == "−" ? "-" : s; }   // 본문 글꼴에 '−'(U+2212) 글리프가 없음

    /// <summary>걷기: 그 다리의 네 방향 키(위 / 왼쪽·아래·오른쪽). 눌러 본 방향은 다리 색으로 진해진다.</summary>
    void BuildMoveView(int leg)
    {
        Key[] keys = { Map[leg][0], Map[leg][2], Map[leg][1], Map[leg][3] };   // 위, 왼쪽, 아래, 오른쪽
        // 네 번째 다리는 자판 그림에 있는 보조 키([ ; ' Enter)로 보여 준다
        if (leg == 3)
            foreach (var lc in transform.root.GetComponentsInChildren<ArtLegController>(true))
                if ((int)lc.controlSet == leg && lc.altUp != Key.None && lc.altDown != Key.None && lc.altLeft != Key.None && lc.altRight != Key.None)
                    keys = new[] { lc.altUp, lc.altLeft, lc.altDown, lc.altRight };
        int[] direction = { 0, 2, 1, 3 };   // TableInput 방향 비트: 위 0, 아래 1, 왼쪽 2, 오른쪽 3
        int mask = ti != null ? ti.GetDirectionMask((LegControlSet)leg) : 0;
        for (int n = 0; n < 4; n++)
        {
            bool pressed = (mask & (1 << direction[n])) != 0, tried = (hallwayKeyMasks[leg] & (1 << direction[n])) != 0;
            view.Add(new KeyView { label = CapLabel(keys[n]), tint = LegPalette.BySlot[leg], hasTint = true, pressed = pressed, lit = tried });
        }
        viewCross = true; viewLeg = leg;
    }

    /// <summary>능력: 그 능력의 키. 힘이 꺼져 있으면 켜는 숫자 키 하나만.</summary>
    void BuildPowerView()
    {
        viewLeg = cur.ownerLeg;
        if (!PowerOn(cur.power)) { var number = PowerKey(cur.power); view.Add(new KeyView { label = CapLabel(number), pressed = Held(number) }); return; }
        foreach (var cap in caps)
        {
            if (cap.done || cap.passive || cap.group != cur.id) continue;
            bool staged = cap.practiceAction >= 0;
            view.Add(new KeyView { label = CapLabel(cap.key), tint = cap.tint, hasTint = cap.hasTint, pressed = Held(cap.key),
                done = staged && cur.practice.Stage > cap.practiceAction, dim = staged && cur.practice.Stage < cap.practiceAction });
        }
        viewCross = cur.id == "iceSlide" && view.Count == 4;
    }

    void DrawKeyBubble(Camera cam, string group, float alpha)
    {
        ThoughtBubbleUI.Begin();
        if (!TryHallwayTableRect(cam, out var table)) { ThoughtBubbleUI.End(); return; }
        Vector2 target = table.center; bool onLeg = false;
        if (viewLeg >= 0)
        {
            var leg = LegLayout.Find(transform.root, viewLeg);
            if (leg != null)
            {
                var bounds = ThoughtTailLayout.TargetBounds(cam, leg);
                if (!float.IsInfinity(bounds.xMin) && !float.IsInfinity(bounds.yMin) && bounds.width + bounds.height > 0f) { target = bounds.center; onLeg = true; }
            }
        }
        int count = view.Count; float k = keySize, g = keyGap;
        float width = viewCross ? 3f * k + 2f * g : count * k + (count - 1) * g, height = viewCross ? 2f * k + g : k;
        float radius = KeyBubbleUI.RadiusFor(width, height, keyBubblePadding);
        float reach = radius * KeyBubbleUI.TailReach;   // 원 중심에서 꼬리 끝까지

        // 자리: 다리 안내는 그 다리의 바깥쪽 위, 테이블 안내는 테이블 왼쪽 위. 꼬리 끝이 대상에 닿을 만큼 떨어뜨린다.
        Vector2 desired;
        if (onLeg)
        {
            float side = target.x < table.center.x ? -1f : 1f;
            Vector2 away = new Vector2(side, target.y < table.center.y ? -.9f : -.45f).normalized;
            desired = target + away * (reach + 8f);
        }
        else
        {
            Vector2 away = new Vector2(-.62f, -.78f);
            desired = table.center + away * (Mathf.Min(table.width, table.height) * .35f + reach);
        }
        desired.x = Mathf.Clamp(desired.x, 24f + radius, ThoughtBubbleUI.VW - 24f - radius);
        desired.y = Mathf.Clamp(desired.y, 140f + radius, ThoughtBubbleUI.VH - 24f - radius);
        // 말풍선은 부드럽게 따라가고(다리가 흔들려도 덜컹거리지 않게), 꼬리는 매 프레임 대상을 바로 가리킨다
        if (bubbleGroup != group) { bubbleGroup = group; bubbleCenter = desired; }
        else bubbleCenter = Vector2.Lerp(bubbleCenter, desired, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
        Vector2 center = bubbleCenter;
        KeyBubbleCenter = center; KeyBubbleRadius = radius; KeyBubbleTarget = target;

        float grow = Mathf.Lerp(.7f, 1f, ThoughtBubbleUI.EaseOut(alpha));
        KeyBubbleUI.Draw(keyBubble, center, radius * grow, target, alpha);
        var matrix = GUI.matrix;   // 키도 말풍선과 함께 커지며 나타남
        GUI.matrix = matrix * Matrix4x4.TRS(center, Quaternion.identity, Vector3.one * grow) * Matrix4x4.TRS(-center, Quaternion.identity, Vector3.one);
        float left = center.x - width * .5f, top = center.y - height * .5f;
        for (int n = 0; n < count; n++)
        {
            var key = view[n];
            Rect r = !viewCross ? new Rect(left + n * (k + g), top, k, k)
                : n == 0 ? new Rect(center.x - k * .5f, top, k, k)
                : new Rect(left + (n - 1) * (k + g), top + k + g, k, k);
            KeyBubbleUI.Key(r, key.label, key.tint, key.hasTint, key.pressed, key.lit, key.done, key.dim, alpha);
        }
        GUI.matrix = matrix;
        ThoughtBubbleUI.End();
    }

    bool TryHallwayTableRect(Camera cam, out Rect rect)
    {
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        if (hallwayTableMeshes != null) foreach (var mesh in hallwayTableMeshes)
        {
            if (mesh == null || !mesh.enabled || !mesh.gameObject.activeInHierarchy) continue;
            var bounds = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                if (!ThoughtBubbleUI.GuiPoint(cam, corner, out var point)) continue;
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
        }
        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return !float.IsInfinity(min.x) && rect.xMax > 0f && rect.xMin < ThoughtBubbleUI.VW
            && rect.yMax > 0f && rect.yMin < ThoughtBubbleUI.VH;
    }


    // ★v7 표지판은 상상 말풍선처럼 '화면에 고정': 카메라가 다 움직인 뒤(렌더 직전) 카메라 기준으로 놓는다 — LateUpdate 순서 무관, 1프레임 지연 없음
    void OnEnable() { UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCamera; }
    void OnDisable() { UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCamera; if (xray != null) xray.SetTutorialMask(-1); }
    void OnBeginCamera(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
    {
        if (board == null || !board.activeSelf || cam == null || cam.cameraType != CameraType.Game || cam != Camera.main) return;
        PoseBoard(cam);
    }

    void PoseBoard() { var cam = Camera.main; if (cam != null) PoseBoard(cam); }

    /// <summary>★v7 화면 공간 배치(상상 말풍선과 같은 방식): 테이블의 화면 투영점 왼쪽·위에 화면 비율로 놓고, 카메라 앞 boardDepth에
    /// 화면과 평행하게 둔다 → 시점을 돌리면 화면에 붙은 채 테이블을 따라간다. 크기는 화면 너비의 screenWidthFraction.</summary>
    void PoseBoard(Camera cam)
    {
        if (root == null) return;
        float t = Time.time * bobSpeed + bobPhase;
        float depth = Mathf.Max(cam.nearClipPlane + 0.5f, boardDepth);
        float visibleH = 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), visibleW = visibleH * cam.aspect;
        float baseW = boardPx.x * baseScale.x, baseH = boardPx.y * baseScale.y;
        float mul = visibleW * screenWidthFraction / Mathf.Max(0.01f, baseW);
        board.transform.localScale = baseScale * mul;
        float hwVp = screenWidthFraction * 0.5f, hhVp = baseH * mul / visibleH * 0.5f;
        // 테이블 화면점(카메라 뒤면 화면 중앙 아래쪽으로 폴백)
        Vector3 vp = cam.WorldToViewportPoint(root.transform.position + Vector3.up * 0.4f);
        if (vp.z <= 0f) vp = new Vector3(0.5f, 0.35f, 1f);
        float side = leftSide ? -1f : 1f;
        float cx = vp.x + side * (boardGapVp + hwVp);
        float cy = vp.y + boardUpVp + hhVp + Mathf.Sin(t) * bobAmpVp;
        // 화면 안 클램프(가장자리 여백 2%/4%)
        cx = Mathf.Clamp(cx, 0.02f + hwVp, 0.98f - hwVp);
        // ★v9b 판 글씨가 화면에서 너무 작아지지 않게(작은 창) 판만 키움 — 판의 피벗이 표지판 모서리라 붙은 채로 커짐
        float unitPx = screenWidthFraction * Screen.width / Mathf.Max(1f, boardPx.x);   // 표지판 1px의 화면 px
        float tabK = Mathf.Max(1f, titleMinPx / Mathf.Max(0.01f, titleFont0 * unitPx));
        if (titleTab != null) titleTab.localScale = Vector3.one * tabK;
        if (noteTab != null) noteTab.localScale = Vector3.one * Mathf.Max(1f, noteMinPx / Mathf.Max(0.01f, noteFont0 * unitPx));
        float tabTopVp = titleTab != null ? hhVp * 2f * (titleTab.sizeDelta.y * tabK / Mathf.Max(1f, boardPx.y)) : 0f;   // 제목 판이 표지판 위로 차지하는 높이
        cy = Mathf.Clamp(cy, 0.04f + hhVp, 0.96f - hhVp - tabTopVp);
        boardVp = new Rect(cx - hwVp, cy - hhVp, hwVp * 2f, hhVp * 2f);   // 제목 칩/안내 줄(OnGUI) 배치용
        Vector3 pos = cam.ViewportToWorldPoint(new Vector3(cx, cy, depth));
        // v8: 화면 고정은 그대로, 카메라 기준 Y로 살짝 돌려 안쪽(테이블 쪽) 가장자리가 멀어지게 → 그쪽이 좁아 보이는 가벼운 원근감
        //   (Euler(0,+θ,0)은 오른쪽 가장자리를 카메라 쪽으로 당김 → 왼쪽 배치(side=-1)는 -θ라야 오른쪽이 멀어짐)
        board.transform.SetPositionAndRotation(pos, cam.transform.rotation * Quaternion.Euler(0f, side * boardYawDeg, Mathf.Sin(t * 0.7f) * 0.8f));
    }

    void Add(Key key, string group, Color tint, bool hasTint, bool passive = false)
    {
        if (template == null || keysRoot == null) return;
        foreach (var c in caps) if (c.key == key && c.group == group && !c.done) return;   // 같은 레슨에 이미 있음
        var slot = keysRoot.Find("Key_" + key.ToString()); if (slot == null) return;   // 자판 그림에 없는 키(방향키 등)
        var srt = slot.GetComponent<RectTransform>();
        var tplGo = srt.sizeDelta.x > 250f ? templateShift : srt.sizeDelta.x > 150f ? templateEnter : template;
        var go = Instantiate(tplGo, keysRoot); go.name = "Cap_" + key; go.SetActive(true);
        var rt = go.GetComponent<RectTransform>(); var trt = tplGo.GetComponent<RectTransform>();
        float pad = (trt.sizeDelta.y - srt.sizeDelta.y) * 0.5f;   // 템플릿 여백(그림자)만큼 바깥으로
        rt.anchoredPosition = srt.anchoredPosition + new Vector2(-pad, pad); rt.sizeDelta = trt.sizeDelta; rt.SetAsLastSibling();
        var lbl = go.transform.Find("Label"); if (lbl != null) { var tx = lbl.GetComponent<Text>(); tx.text = LabelOf(key); if ((IsArrow(key) || key == Key.Digit1 || key == Key.Digit2 || key == Key.Digit3 || key == Key.Digit4 || key == Key.Digit5) && arrowFont != null) tx.font = arrowFont; /* 화살표·숫자는 고딕(개구체 1이 I처럼 보임) */ if (tx.text.Length > 2) tx.fontSize = Mathf.RoundToInt(tx.fontSize * 0.62f); }
        // ★v7d 다리 색이 잘 보이게: 키캡 면 전체를 그 색으로 옅게 물들이고(파스텔), 아래 띠는 더 두껍고 진하게
        var capImg = go.GetComponent<Image>(); if (capImg != null) capImg.color = hasTint ? Color.Lerp(Color.white, tint, 0.55f) : Color.white;
        var bar = go.transform.Find("Bar");
        if (bar != null)
        {
            if (hasTint)
            {
                var im = bar.GetComponent<Image>(); var col = tint; col.a = 1f; im.color = col;
                var brt = bar.GetComponent<RectTransform>(); float bw = srt.sizeDelta.x, bh = srt.sizeDelta.y, nh = 14f;
                brt.anchoredPosition = new Vector2(pad + bw * 0.08f, -(pad + bh - 4f - nh)); brt.sizeDelta = new Vector2(bw * 0.84f, nh);   // 키 면 아래쪽 4px 위에 14px 띠
            }
            else bar.gameObject.SetActive(false);
        }
        var cg = go.GetComponent<CanvasGroup>(); if (cg == null) cg = go.AddComponent<CanvasGroup>(); cg.alpha = 0f;
        rt.localScale = Vector3.one * 0.6f;
        caps.Add(new Cap { key = key, group = group, go = go, cg = cg, rt = rt, alpha = 0f, passive = passive, tint = tint, hasTint = hasTint });
    }

    /// <summary>검증용: 키를 누른 것으로 처리.</summary>
    public void DebugPress(Key key)
    {
        foreach (var c in caps) if (c.key == key && !c.done && !c.passive && c.group == visibleGroup)
        { if (c.group == "pose") DismissGroup("pose"); else { var l = LessonById(c.group); if (l != null && l.practice == null) Finish(l); } return; }
    }
    /// <summary>지금 보이는 그룹의 키캡 수.</summary>
    public int VisibleCount { get { int n = 0; foreach (var c in caps) if (!c.done && c.group == visibleGroup) n++; return n; } }
    public string CurrentLesson => visibleGroup ?? "";
    /// <summary>걷기 안내(네 다리)가 끝났는지 — 복도 조교(HallwayCoach)가 이 뒤부터 '못 나가는지' 지켜본다.</summary>
    public bool MoveDone => moveDone;
    public string TitleText => titleText;
    public int PracticeStage => cur?.practice?.Stage ?? -1;
    public string GrantedList => string.Join(",", granted);
    public bool BoardVisible => board != null && board.activeSelf && boardGroup != null && boardGroup.alpha > 0.5f;
    public bool ThoughtVisible => thoughtAlpha > 0.5f;
    /// <summary>뒤집혔을 때 말풍선에 뜨는 키("1", 바로서기를 다 썼으면 "F1").</summary>
    public string FlipKey => flipKey;
    public void RestoreKnownPowers(int mask)
    {
        string[] names={"giraffe","tennis","ice","squid"};
        for(int i=0;i<4;i++)if((mask&(1<<i))!=0){seenOff.Remove(names[i]);granted.Remove(names[i]);}
    }

}
