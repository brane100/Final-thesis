using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using TMPro;
using DanceOverlay;

public static class BuildDanceScene
{
    static Sprite _uiSprite;

    public static void Execute()
    {
        AssetDatabase.Refresh();
        Scene scene = SceneManager.GetActiveScene();
        _uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        // ---------- Camera ----------
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
        }
        cam.transform.position = Vector3.zero;
        cam.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 1000f;

        // ---------- Assets ----------
        var glowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/DanceOverlay/Materials/DancerGlow.mat");
        var feedMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/DanceOverlay/Materials/WebcamFeed.mat");
        var model = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>("Assets/DanceOverlay/Models/movenet-lightning.onnx");

        // ---------- Webcam background quad ----------
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "WebcamBackground";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        var quadRend = quad.GetComponent<MeshRenderer>();
        quadRend.sharedMaterial = feedMat;
        quadRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quadRend.receiveShadows = false;
        var fill = quad.AddComponent<CameraFillQuad>();
        SetRef(fill, "_camera", cam);
        SetFloat(fill, "_distance", 8f);

        // ---------- Dancer placeholder ----------
        var dancer = new GameObject("Dancer");
        dancer.transform.position = new Vector3(0f, 0f, 4f);
        var animator = dancer.AddComponent<Animator>();
        var dancerCtrl = dancer.AddComponent<DancerController>();
        SetRef(dancerCtrl, "_animator", animator);

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "PlaceholderBody";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(dancer.transform, false);
        var bodyRend = body.GetComponent<MeshRenderer>();
        bodyRend.sharedMaterial = glowMat;

        // ---------- Systems ----------
        var systems = new GameObject("DanceSystems");
        var webcam = systems.AddComponent<WebcamManager>();
        var pose = systems.AddComponent<PoseEstimator>();
        var calib = systems.AddComponent<CalibrationController>();
        var anchor = systems.AddComponent<HybridAnchorController>();
        var scorer = systems.AddComponent<PoseScorer>();
        var glow = systems.AddComponent<GlowFeedback>();
        var app = systems.AddComponent<AppController>();

        SetRef(pose, "_modelAsset", model);
        SetRef(anchor, "_camera", cam);
        SetRef(anchor, "_dancerRoot", dancer.transform);
        SetRef(scorer, "_camera", cam);
        SetRefArray(glow, "_renderers", new Object[] { bodyRend });

        SetRef(app, "_webcam", webcam);
        SetRef(app, "_pose", pose);
        SetRef(app, "_dancer", dancerCtrl);
        SetRef(app, "_calibration", calib);
        SetRef(app, "_anchor", anchor);
        SetRef(app, "_scorer", scorer);
        SetRef(app, "_glow", glow);
        SetRef(app, "_webcamQuad", quadRend);

        // ---------- UI ----------
        var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var esGo = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
            var moduleType = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (moduleType != null) esGo.AddComponent(moduleType);
            else esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        TextMeshProUGUI status = MakeText("StatusText", canvasGo.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(20f, -20f), new Vector2(700f, 40f), TextAlignmentOptions.TopLeft, 26);

        TextMeshProUGUI scoreText = MakeText("ScoreText", canvasGo.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-20f, -20f), new Vector2(220f, 48f), TextAlignmentOptions.Right, 40);
        scoreText.text = "--";

        // Score bar (background + filled foreground)
        var barBg = MakeImage("ScoreBarBg", canvasGo.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-20f, -76f), new Vector2(300f, 22f), new Color(0f, 0f, 0f, 0.5f));
        var barFill = MakeImage("ScoreBarFill", barBg.transform,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.6f, 0.6f, 0.2f, 1f));
        StretchFull(barFill.rectTransform);
        barFill.type = Image.Type.Filled;
        barFill.fillMethod = Image.FillMethod.Horizontal;
        barFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        barFill.fillAmount = 0f;

        Button calibrateBtn = MakeButton("CalibrateButton", "Calibrate", canvasGo.transform, new Vector2(20f, 20f));
        Button playBtn = MakeButton("PlayPauseButton", "Play / Pause", canvasGo.transform, new Vector2(210f, 20f));
        Button restartBtn = MakeButton("RestartButton", "Restart", canvasGo.transform, new Vector2(400f, 20f));

        var ui = canvasGo.AddComponent<DanceOverlayUI>();
        SetRef(ui, "_app", app);
        SetRef(ui, "_statusText", status);
        SetRef(ui, "_playPauseButton", playBtn);
        SetRef(ui, "_restartButton", restartBtn);
        SetRef(ui, "_calibrateButton", calibrateBtn);

        SetRef(glow, "_scoreBar", barFill);
        SetRef(glow, "_scoreText", scoreText);

        // ---------- Save ----------
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[BuildDanceScene] DONE. model={(model != null)} glowMat={(glowMat != null)} feedMat={(feedMat != null)} uiSprite={(_uiSprite != null)}");
    }

    // ---------- UI helpers ----------
    static TextMeshProUGUI MakeText(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
        Vector2 pos, Vector2 size, TextAlignmentOptions align, float fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = fontSize; t.alignment = align; t.color = Color.white; t.text = "";
        t.enableWordWrapping = false;
        return t;
    }

    static Image MakeImage(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
        Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color; img.sprite = _uiSprite; img.type = Image.Type.Sliced;
        return img;
    }

    static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    static Button MakeButton(string name, string label, Transform parent, Vector2 anchoredPos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero; rt.pivot = Vector2.zero;
        rt.anchoredPosition = anchoredPos; rt.sizeDelta = new Vector2(180f, 50f);
        var img = go.GetComponent<Image>();
        img.color = new Color(0.15f, 0.15f, 0.18f, 0.9f); img.sprite = _uiSprite; img.type = Image.Type.Sliced;

        var txtGo = new GameObject("Text", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        StretchFull(txtGo.GetComponent<RectTransform>());
        var txt = txtGo.AddComponent<TextMeshProUGUI>();
        txt.text = label; txt.alignment = TextAlignmentOptions.Center; txt.fontSize = 22; txt.color = Color.white;

        return go.GetComponent<Button>();
    }

    // ---------- Serialized-field helpers ----------
    static void SetRef(Component c, string field, Object value)
    {
        var so = new SerializedObject(c);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogError($"[BuildDanceScene] {c.GetType().Name} has no field '{field}'"); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetFloat(Component c, string field, float value)
    {
        var so = new SerializedObject(c);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogError($"[BuildDanceScene] {c.GetType().Name} has no field '{field}'"); return; }
        p.floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetRefArray(Component c, string field, Object[] values)
    {
        var so = new SerializedObject(c);
        var p = so.FindProperty(field);
        if (p == null) { Debug.LogError($"[BuildDanceScene] {c.GetType().Name} has no field '{field}'"); return; }
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
