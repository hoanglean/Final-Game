using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using OooAdventure;

[InitializeOnLoad]
public static class VerifyJakeAbilities
{
    const string ReportPath = "Library/JakeAbilitiesVerification.txt";
    static readonly StringBuilder Log = new StringBuilder();
    static Keyboard keyboard;
    static int stage;
    static double nextTime, deadline;
    static bool started;
    static int pendingExitCode = -1;

    static VerifyJakeAbilities()
    {
        if (!Environment.GetCommandLineArgs().Contains("-verifyJakeAbilities")) return;
        EditorApplication.delayCall += Begin;
    }

    static void Begin()
    {
        if (started) return;
        started = true;
        if (File.Exists(ReportPath)) File.Delete(ReportPath);
        try
        {
            VerifyStaticAssetsAndAllScenes();
            EditorSceneManager.OpenScene("Assets/Scenes/Chapter01/Level01_FrozenForest.unity", OpenSceneMode.Single);
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.isPlaying = true;
        }
        catch (Exception ex)
        {
            Fail("STATIC", ex);
        }
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            Application.runInBackground = true;
            stage = 0;
            nextTime = EditorApplication.timeSinceStartup + 0.5;
            deadline = EditorApplication.timeSinceStartup + 90;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update -= Tick;
        }
        else if (state == PlayModeStateChange.EnteredEditMode && pendingExitCode >= 0)
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.Exit(pendingExitCode);
        }
    }

    static void VerifyStaticAssetsAndAllScenes()
    {
        // 1. Verify Prefabs + Animators + Animation Events
        var shieldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Shared/Jake/JakeShield.prefab");
        Assert(shieldPrefab != null, "JakeShield.prefab missing");
        Assert(shieldPrefab.CompareTag("JakeShield"), "JakeShield tag wrong");
        Assert(shieldPrefab.layer == LayerMask.NameToLayer("JakeShield"), "JakeShield layer wrong");
        var shieldRb = shieldPrefab.GetComponent<Rigidbody2D>();
        Assert(shieldRb != null && shieldRb.bodyType == RigidbodyType2D.Kinematic && shieldRb.constraints == RigidbodyConstraints2D.FreezeAll, "JakeShield Kinematic RB missing");
        var shieldCol = shieldPrefab.GetComponent<CircleCollider2D>();
        Assert(shieldCol != null && shieldCol.isTrigger, "JakeShield Trigger collider missing");
        var shieldAnim = shieldPrefab.GetComponent<Animator>();
        Assert(shieldAnim != null && shieldAnim.runtimeAnimatorController != null && shieldAnim.runtimeAnimatorController.animationClips.Length == 4, "JakeShield Animator/Clips missing");
        Assert(shieldAnim.runtimeAnimatorController.animationClips.Any(c => c.events.Any(e => e.functionName == "OnShieldSummonEvent")), "Shield Summon AnimationEvent missing");
        Assert(shieldAnim.runtimeAnimatorController.animationClips.Any(c => c.events.Any(e => e.functionName == "OnShieldBlockEvent")), "Shield Block AnimationEvent missing");

        foreach (string bp in new[]
        {
            "Assets/Prefabs/Chapter03/Jake/JakeBridge_Village.prefab",
            "Assets/Prefabs/Chapter03/Jake/JakeBridge_Temp.prefab"
        })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(bp);
            Assert(prefab != null, bp + " missing");
            Assert(prefab.CompareTag("JakeBridge"), bp + " tag wrong");
            Assert(prefab.layer == LayerMask.NameToLayer("Ground"), bp + " layer wrong");
            var rb = prefab.GetComponent<Rigidbody2D>();
            Assert(rb != null && rb.bodyType == RigidbodyType2D.Kinematic, bp + " Kinematic RB missing");
            var col = prefab.GetComponent<BoxCollider2D>();
            Assert(col != null && !col.enabled, bp + " BoxCollider2D should start disabled (keyframed by Build.anim)");
            var anim = prefab.GetComponent<Animator>();
            Assert(anim != null && anim.runtimeAnimatorController != null && anim.runtimeAnimatorController.animationClips.Length == 3, bp + " Animator/Clips missing");
            Assert(anim.runtimeAnimatorController.animationClips.Any(c => c.events.Any(e => e.functionName == "OnBridgeBuildEvent")), bp + " Build AnimationEvent missing");
            var audio = prefab.GetComponent<AudioSource>();
            Assert(audio != null && Mathf.Approximately(audio.spatialBlend, 1f), bp + " 3D AudioSource missing");
            var bridge = prefab.GetComponent<JakeBridgeBehaviour>();
            Assert(bridge.endCharacter != null && bridge.endCharacter.sprite != null,
                bp + " missing Jake at the end of the deck");
            Assert(bridge.bridgeRenderer != null && bridge.bridgeRenderer.size.y < bridge.bridgeRenderer.sprite.bounds.size.y,
                bp + " deck must only tile horizontally");
        }

        // 2. Verify Home Guide rows
        var home = EditorSceneManager.OpenScene("Assets/Scenes/Home.unity", OpenSceneMode.Single);
        var homeTexts = home.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TMP_Text>(true)).Select(t => t.text).ToArray();
        Assert(homeTexts.Contains("Q") && homeTexts.Any(t => t.Contains("Khiên Jake")), "Home Guide Q row missing");
        Assert(homeTexts.Contains("K") && homeTexts.Any(t => t.Contains("Cầu Jake")), "Home Guide K row missing");

        // 3. Verify all 30 gameplay scenes
        var scenePaths = Directory.GetFiles("Assets/Scenes", "*.unity", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/'))
            .Where(p => !p.EndsWith("/Home.unity", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p)
            .ToArray();
        Assert(scenePaths.Length == 30, "Expected 30 gameplay scenes, got " + scenePaths.Length);

        int bridgeAnchorsChecked = 0, shieldShrinesChecked = 0;
        foreach (string path in scenePaths)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var finn = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FinnController>(true)).Single();
            Assert(finn.CompareTag("Player"), "Finn tag != Player in " + path);
            Assert(finn.shieldPrefab != null && finn.shieldAnchor != null && finn.tempBridgePrefab != null && finn.bridgeSpawnAnchor != null, "Finn Jake refs missing in " + path);

            var hud = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<JakeSkillHud>(true)).Single();
            Assert(hud.shieldSlot != null && hud.shieldFill != null && hud.shieldFill.type == Image.Type.Filled, "Shield HUD invalid in " + path);
            Assert(hud.bridgeSlot != null && hud.bridgeFill != null && hud.bridgeFill.type == Image.Type.Filled, "Bridge HUD invalid in " + path);
            bool expectedCh3 = scene.name.StartsWith("C3_") || scene.name == "Boss03_DarkKnight";
            Assert(hud.bridgeSlot.activeSelf == expectedCh3, $"Bridge HUD active mismatch in {path}: {hud.bridgeSlot.activeSelf} vs {expectedCh3}");

            foreach (var dev in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LevelDevice>(true)))
            {
                var box = dev.GetComponent<BoxCollider2D>();
                var rb = dev.GetComponent<Rigidbody2D>();
                Assert(box != null && box.isTrigger && rb != null && rb.bodyType == RigidbodyType2D.Kinematic, $"LevelDevice trigger/RB invalid in {path}");
                if (dev.kind == LevelDevice.Kind.Bridge)
                {
                    Assert(dev.bridgePrefab != null && dev.spawnPoint != null && dev.activeSprite != null && dev.animator != null && dev.target == null, $"Jake Anchor setup invalid in {path}");
                    bridgeAnchorsChecked++;
                }
                else if (dev.kind == LevelDevice.Kind.Shield)
                {
                    Assert(dev.animator != null, $"Jake Shield shrine animator missing in {path}");
                    shieldShrinesChecked++;
                }
            }
        }

        Assert(bridgeAnchorsChecked == 3, "Expected 3 Jake Bridge anchors, got " + bridgeAnchorsChecked);
        Assert(shieldShrinesChecked == 3, "Expected 3 Jake Shield shrines, got " + shieldShrinesChecked);
        Log.AppendLine($"PASS [Static]: All 3 Jake Prefabs, Animator clips and AnimationEvents, Home Guide, 30/30 scenes, 3 Bridge Anchors, and 3 Shield Shrines verified.");
    }

    static Key[] pendingKeys;
    static bool hasPendingKeys;
    static InputSettings.EditorInputBehaviorInPlayMode savedEditorBehavior;
    static InputSettings.BackgroundBehavior savedBgBehavior;
    static bool savedInputSettings;

    static void Press(params Key[] keys)
    {
        if (keyboard == null)
        {
            savedBgBehavior = InputSystem.settings.backgroundBehavior;
            savedEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            savedInputSettings = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("JakeVerificationKeyboard");
            InputSystem.EnableDevice(keyboard);
            InputSystem.onBeforeUpdate += FlushPendingKeys;
        }
        pendingKeys = keys;
        hasPendingKeys = true;
    }

    static void FlushPendingKeys()
    {
        if (!hasPendingKeys || keyboard == null) return;
        if ((InputState.currentUpdateType & InputUpdateType.Dynamic) == 0) return;
        hasPendingKeys = false;
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(pendingKeys ?? Array.Empty<Key>()));
    }

    static void Wait(double seconds, int nextStage)
    {
        nextTime = EditorApplication.timeSinceStartup + seconds;
        stage = nextStage;
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < nextTime) return;
        try
        {
            Assert(EditorApplication.timeSinceStartup < deadline, "Timed out at stage " + stage);
            var game = Level01Game.Instance;
            var finn = game != null ? game.player : null;
            var hud = UnityEngine.Object.FindFirstObjectByType<JakeSkillHud>();

            switch (stage)
            {
                // === CHAPTER 1: Q works, K disabled, blocks projectile, does NOT block pitfall ===
                case 0:
                    Assert(SceneManager.GetActiveScene().name == "Level01_FrozenForest", "Expected Level01_FrozenForest");
                    Assert(finn != null && !finn.CanUseJakeBridge, "Ch1 should not allow Jake Bridge");
                    Assert(hud != null && hud.shieldSlot.activeSelf && !hud.bridgeSlot.activeSelf, "Ch1 HUD slot visibility wrong");
                    foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) e.enabled = false;
                    Press(Key.K);
                    Wait(0.15, 1);
                    break;
                case 1:
                    Assert(UnityEngine.Object.FindObjectsByType<JakeBridgeBehaviour>(FindObjectsSortMode.None).Length == 0, "K should NOT create a bridge in Chapter 1");
                    Press(Key.Q);
                    Wait(0.25, 2);
                    break;
                case 2:
                    Press();
                    Assert(finn.HasActiveShield, $"Q did not spawn Jake Shield in Ch1 (kb={Keyboard.current?.name}, prefab={finn.shieldPrefab != null}, playing={game.IsPlaying}, dead={finn.IsDead})");
                    var shield = UnityEngine.Object.FindFirstObjectByType<JakeShieldBehaviour>();
                    Assert(shield != null && shield.transform.IsChildOf(finn.transform), "JakeShield not parented to Finn");
                    // Shoot an IceBolt directly into the shield
                    var iceBoltPrefab = AssetDatabase.LoadAssetAtPath<IceProjectile>("Assets/Prefabs/Chapter01/Enemies/IceBolt.prefab");
                    UnityEngine.Object.Instantiate(iceBoltPrefab, finn.transform.position + new Vector3(1.4f, 0.65f, 0f), Quaternion.identity).Launch(Vector2.left);
                    Wait(0.35, 3);
                    break;
                case 3:
                    Assert(finn.Health == 100, "Jake Shield failed to block IceBolt projectile! HP=" + finn.Health);
                    // Direct enemy melee damage should also be blocked
                    finn.TakeDamage(25, finn.transform.position + Vector3.right);
                    Assert(finn.Health == 100, "Jake Shield failed to block melee TakeDamage! HP=" + finn.Health);
                    // Pitfall/Hazard bypasses shield!
                    finn.TakeDamage(100, finn.transform.position, true);
                    Assert(finn.IsDead, "Pitfall/Hazard should bypass Jake Shield!");
                    Log.AppendLine("PASS [Ch1 Level01]: Q spawns animated JakeShield prefab & blocks projectiles + melee; K disabled; pitfall bypasses shield.");
                    SceneManager.LoadScene("C2_01_CityGate");
                    Wait(0.8, 10);
                    break;

                // === CHAPTER 2: Q works, K disabled ===
                case 10:
                    Assert(SceneManager.GetActiveScene().name == "C2_01_CityGate", "Expected C2_01_CityGate");
                    Assert(finn != null && !finn.CanUseJakeBridge && hud != null && hud.shieldSlot.activeSelf && !hud.bridgeSlot.activeSelf, "Ch2 state/HUD wrong");
                    foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) e.enabled = false;
                    Press(Key.K);
                    Wait(0.15, 11);
                    break;
                case 11:
                    Assert(UnityEngine.Object.FindObjectsByType<JakeBridgeBehaviour>(FindObjectsSortMode.None).Length == 0, "K should NOT create bridge in Ch2");
                    Press(Key.Q);
                    Wait(0.25, 12);
                    break;
                case 12:
                    Press();
                    Assert(finn.HasActiveShield, "Q did not spawn Jake Shield in Chapter 2");
                    Log.AppendLine("PASS [Ch2 C2_01]: Q spawns JakeShield on Chapter 2; K disabled.");
                    SceneManager.LoadScene("Boss01_FrostGuardian");
                    Wait(0.8, 15);
                    break;

                // === BOSS ARENA: Q works ===
                case 15:
                    Assert(SceneManager.GetActiveScene().name == "Boss01_FrostGuardian", "Expected Boss01_FrostGuardian");
                    Press(Key.Q);
                    Wait(0.15, 16);
                    break;
                case 16:
                    Press();
                    Assert(finn.HasActiveShield, "Q did not spawn Jake Shield in Boss Arena");
                    Log.AppendLine("PASS [Boss01]: Q spawns JakeShield in Boss Arena.");
                    SceneManager.LoadScene("C3_01_Village");
                    Wait(0.8, 20);
                    break;

                // === CHAPTER 3 VILLAGE: Trigger Anchor Bridge via K + Temp Bridge via K + Q Shield ===
                case 20:
                    Assert(SceneManager.GetActiveScene().name == "C3_01_Village", "Expected C3_01_Village");
                    Assert(finn != null && finn.CanUseJakeBridge && hud != null && hud.shieldSlot.activeSelf && hud.bridgeSlot.activeSelf, "Ch3 state/HUD wrong");
                    foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) e.enabled = false;
                    var anchor = UnityEngine.Object.FindObjectsByType<LevelDevice>(FindObjectsSortMode.None).Single(d => d.kind == LevelDevice.Kind.Bridge);
                    Warp(finn, anchor.transform.position);
                    Wait(0.25, 21);
                    break;
                case 21:
                    Assert(LevelDevice.ActiveBridgeAnchor != null, "Jake Anchor Trigger 2D did not detect Finn!");
                    Press(Key.K);
                    Wait(0.56, 22);
                    break;
                case 22:
                    Press();
                    var anchor2 = UnityEngine.Object.FindObjectsByType<LevelDevice>(FindObjectsSortMode.None).Single(d => d.kind == LevelDevice.Kind.Bridge);
                    Assert(anchor2.IsActivated, "Jake Anchor did not activate on K");
                    var bridges = UnityEngine.Object.FindObjectsByType<JakeBridgeBehaviour>(FindObjectsSortMode.None);
                    Assert(bridges.Length == 1 && !bridges[0].IsTemporary, "Permanent anchor bridge was not instantiated via Prefab");
                    Assert(bridges[0].surfaceCollider.enabled, "Bridge BoxCollider2D was not enabled by JakeBridge_Build.anim keyframe!");
                    // Test walking/standing on instantiated bridge
                    Warp(finn, bridges[0].surfaceCollider.bounds.center + Vector3.up * 0.4f);
                    Wait(0.35, 23);
                    break;
                case 23:
                    Assert(finn.Grounded, "Finn did not stand solidly on instantiated Jake Bridge!");
                    // Test pressing K away from anchor to summon temporary bridge!
                    Warp(finn, new Vector2(3f, 0.2f));
                    Wait(0.15, 24);
                    break;
                case 24:
                    Press(Key.K);
                    Wait(0.56, 25);
                    break;
                case 25:
                    Press();
                    Assert(finn.HasActiveTempBridge, "K did not instantiate temporary Jake Bridge in Chapter 3");
                    var tempBridge = UnityEngine.Object.FindObjectsByType<JakeBridgeBehaviour>(FindObjectsSortMode.None).FirstOrDefault(b => b.IsTemporary);
                    Assert(tempBridge != null && tempBridge.surfaceCollider.enabled, "Temp Jake Bridge collider not enabled via Build.anim");
                    Assert(tempBridge.endCharacter != null && tempBridge.endCharacter.sprite != null &&
                        tempBridge.endCharacter.sprite.name == "Jake-Cartoon-Network", "Temporary bridge lost Jake artwork");
                    Assert(Mathf.Approximately(tempBridge.endCharacter.transform.localPosition.x,
                        tempBridge.direction * (tempBridge.spanWidth - .25f)), "Jake artwork is not at the end of the bridge");
                    Assert(Mathf.Abs(tempBridge.endCharacter.transform.lossyScale.x - 1f)<.08f,
                        "Jake face is still squashed after building");
                    Log.AppendLine("PASS [Jake stretch]: Temporary bridge reached full span with Jake's face at the endpoint.");
                    Press(Key.Q);
                    Wait(0.15, 26);
                    break;
                case 26:
                    Press();
                    Assert(finn.HasActiveShield, "Q did not spawn Jake Shield in Chapter 3");
                    Log.AppendLine("PASS [Ch3 C3_01]: Anchor Trigger 2D + K instantiates permanent JakeBridge with animated collider & solid footing; K anywhere in Ch3 instantiates temporary JakeBridge; Q spawns JakeShield.");
                    SceneManager.LoadScene("C3_07_ThroneHall");
                    Wait(0.8, 30);
                    break;

                // === CHAPTER 3 THRONE HALL: Shield Shrine Recharge ===
                case 30:
                    Assert(SceneManager.GetActiveScene().name == "C3_07_ThroneHall", "Expected C3_07_ThroneHall");
                    foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) e.enabled = false;
                    var shrine = UnityEngine.Object.FindObjectsByType<LevelDevice>(FindObjectsSortMode.None).Single(d => d.kind == LevelDevice.Kind.Shield);
                    Warp(finn, shrine.transform.position);
                    Wait(0.25, 31);
                    break;
                case 31:
                    Press(Key.E);
                    Wait(0.2, 32);
                    break;
                case 32:
                    Press();
                    Assert(finn.HasActiveShield && finn.ShieldRemaining > 3.1f, "Jake Shield shrine did not grant 4s empowered shield! rem=" + finn.ShieldRemaining);
                    Log.AppendLine("PASS [Ch3 C3_07]: Jake Shield shrine Trigger 2D + E grants empowered 4s JakeShield.");
                    Finish("PASS\n" + Log);
                    break;
            }
        }
        catch (Exception ex)
        {
            Fail("STAGE " + stage, ex);
        }
    }

    static void Warp(FinnController finn, Vector2 pos)
    {
        finn.Body.position = pos;
        finn.transform.position = pos;
        finn.Body.linearVelocity = Vector2.zero;
        Physics2D.SyncTransforms();
    }

    static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    static void Fail(string where, Exception ex)
    {
        Finish($"ERROR [{where}]: {ex}\n{Log}");
    }

    static void Finish(string report)
    {
        File.WriteAllText(ReportPath, report);
        EditorApplication.update -= Tick;
        InputSystem.onBeforeUpdate -= FlushPendingKeys;
        if (keyboard != null) { InputSystem.RemoveDevice(keyboard); keyboard = null; }
        if (savedInputSettings)
        {
            InputSystem.settings.backgroundBehavior = savedBgBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
            savedInputSettings = false;
        }
        pendingExitCode = report.StartsWith("PASS") ? 0 : 1;
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
        }
        else
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.Exit(pendingExitCode);
        }
    }
}
