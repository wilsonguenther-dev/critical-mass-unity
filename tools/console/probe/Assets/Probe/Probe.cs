using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Builds its scene in code, says on the screen and in probe.txt what the machine really gives the game, and moves the cube
/// with the left stick. With the argument -probeQuit it saves a picture after a few seconds and ends.
/// </summary>
public sealed class Probe : MonoBehaviour
{
    public Material Toon;
    Transform _cube;
    Text _text;
    float _dt = 1f / 60f;
    int _frames, _b;
    bool _quit, _shot;

    void Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        _quit = Array.IndexOf(args, "-probeQuit") >= 0;
        Application.targetFrameRate = 60;
        var cam = new GameObject("Camera").AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(new Vector3(0f, 6f, -5f), Quaternion.Euler(50f, 0f, 0f));
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.8f, 0.9f);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(cube.GetComponent<Collider>());
        cube.GetComponent<Renderer>().sharedMaterial = Toon;
        _cube = cube.transform;
        _cube.localScale = Vector3.one * 1.6f;

        var canvas = new GameObject("Canvas").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        _text = new GameObject("Text").AddComponent<Text>();
        _text.transform.SetParent(canvas.transform, false);
        _text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _text.fontSize = 34;
        _text.color = new Color(0.09f, 0.14f, 0.23f);
        var r = (RectTransform)_text.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(100, 60); r.offsetMax = new Vector2(-100, -60);

        var facts = new StringBuilder();
        facts.AppendLine($"unity={Application.unityVersion} platform={Application.platform} il2cpp={IsIl2Cpp} process64={Environment.Is64BitProcess}");
        facts.AppendLine($"api={SystemInfo.graphicsDeviceType} version=\"{SystemInfo.graphicsDeviceVersion}\" gpu=\"{SystemInfo.graphicsDeviceName}\"");
        facts.AppendLine($"shaderLevel={SystemInfo.graphicsShaderLevel} compute={SystemInfo.supportsComputeShaders} vram={SystemInfo.graphicsMemorySize}MB ram={SystemInfo.systemMemorySize}MB cores={SystemInfo.processorCount} cpu=\"{SystemInfo.processorType}\"");
        facts.AppendLine($"screen={Screen.width}x{Screen.height} display={Screen.currentResolution} pipeline={UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} of {QualitySettings.names.Length}");
        facts.AppendLine($"data={Application.persistentDataPath} args=[{string.Join("|", args)}]");
        Debug.Log("[CM.Probe] " + facts.ToString().Replace("\n", "\n[CM.Probe] "));
        File.WriteAllText(Path.Combine(Application.persistentDataPath, "probe.txt"), facts.ToString());
    }

    static bool IsIl2Cpp =>
#if ENABLE_IL2CPP
        true;
#else
        false;
#endif

    void Update()
    {
        _frames++;
        _dt = Mathf.Lerp(_dt, Time.unscaledDeltaTime, 0.05f);
        Gamepad pad = Gamepad.current;
        Vector2 move = pad != null ? pad.leftStick.ReadValue() : Vector2.zero;
        if (pad != null && pad.buttonEast.wasPressedThisFrame) _b++;
        _cube.position += new Vector3(move.x, 0f, move.y) * (4f * Time.deltaTime);
        _cube.Rotate(0f, 30f * Time.deltaTime, 0f);
        _text.text = $"{SystemInfo.graphicsDeviceType}  {Screen.width}x{Screen.height}  {1f / _dt:0} frames a second  controller: {(pad != null ? pad.displayName : "none")}  B pressed: {_b}";
        if (!_quit) return;
        if (Time.realtimeSinceStartup > 8f && !_shot && _frames > 30)
        {
            _shot = true;
            ScreenCapture.CaptureScreenshot(Path.Combine(Application.persistentDataPath, "probe.png"));
        }
        if (Time.realtimeSinceStartup > 14f && _shot)
        {
            Debug.Log($"[CM.Probe] END frames={_frames} fps={1f / _dt:0.0}");
            File.AppendAllText(Path.Combine(Application.persistentDataPath, "probe.txt"), $"END frames={_frames}\n");
            _quit = false;
            Application.Quit(0);
        }
    }
}
