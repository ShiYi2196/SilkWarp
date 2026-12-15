using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace SilksongCollectibleMap
{
    [BepInPlugin("local.silksong.silkwarp", "SilkWarp", "1.0.1")]
    public sealed partial class SilkWarp : BaseUnityPlugin
    {
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private static readonly MethodInfo protect = typeof(HeroController).GetMethod("StartInvulnerable",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(float) }, null);
        private Task<TerrainIndex> loading;
        private TerrainIndex atlas;
        private string directory;
        private volatile string progress = "正在读取地形";
        private string notice;
        private float noticeUntil;
        private static bool visible;
        private bool travelling;
        private readonly Harmony cursorHooks = new Harmony("local.silksong.silkwarp.cursor");
        private bool oldCursor, oldInput;
        private CursorLockMode oldLock;
        private float oldScale;
        private InputHandler input;
        private string sourceScene;

        private void Awake()
        {
            try
            {
                var setter = AccessTools.Method(typeof(InputHandler), "SetCursorVisible", new[] { typeof(bool) });
                if (setter != null)
                    cursorHooks.Patch(setter, prefix: new HarmonyMethod(typeof(SilkWarp), nameof(KeepMapCursor)));
                else Logger.LogWarning("Cursor hook unavailable, using LateUpdate");
            }
            catch (Exception error) { Logger.LogWarning(error); }
            directory = Path.Combine(Paths.BepInExRootPath, "cache", "SilkWarp");
            LoadMap(false);
        }

        private static void KeepMapCursor(ref bool __0)
        {
            if (visible) __0 = true;
        }

        private void LateUpdate()
        {
            if (!visible) return;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        private void LoadMap(bool rebuild)
        {
            string streaming = Application.streamingAssetsPath;
            var token = lifetime.Token;
            loading = Task.Run(() =>
            {
                string hash = File.ReadAllText(Path.Combine(streaming, "aa", "catalog.hash")).Trim();
                if (!rebuild && File.Exists(Path.Combine(directory, "terrain_index.json")))
                {
                    try
                    {
                        var cached = TerrainIndex.Read(directory, hash);
                        if (cached.Tiles.TrueForAll(tile => File.Exists(Path.Combine(directory, tile.File)))) return cached;
                    }
                    catch (Exception error) { Logger.LogWarning(error.Message); }
                }
                var result = TerrainCacheBuilder.Build(streaming, directory, status => progress = status,
                    message => Logger.LogInfo(message), 1, token);
                if (!result.Success) throw new InvalidDataException(result.Error);
                return TerrainIndex.Read(directory, hash);
            }, token);
        }

        private void Notify(string message)
        {
            notice = message;
            noticeUntil = Time.realtimeSinceStartup + 3f;
        }

        private static bool Playable(GameManager manager, HeroController hero)
        {
            return manager != null && hero != null && manager.IsGameplayScene() && !manager.IsGamePaused()
                && !manager.IsInSceneTransition && manager.HasFinishedEnteringScene && !hero.cState.dead
                && !hero.DoingHazardRespawn && !hero.controlReqlinquished && hero.CanInput();
        }

        private void Update()
        {
            if (loading != null && loading.IsCompleted)
            {
                if (loading.IsFaulted) Logger.LogError(loading.Exception.GetBaseException());
                else if (!loading.IsCanceled)
                {
                    atlas = loading.Result;
                    Logger.LogInfo($"SilkWarp ready: {atlas.Rooms.Count} rooms. F8 opens the map.");
                }
                loading = null;
            }
            if (travelling || (!visible && !Input.GetKeyDown(KeyCode.F8))) return;
            try
            {
                if (visible)
                {
                    if (Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.Escape) || !StillHere()) Close();
                    else HandleMap();
                    return;
                }
                if (loading != null) { Notify(progress); return; }
                if (atlas == null)
                {
                    LoadMap(true);
                    Notify("正在重新生成地图");
                    return;
                }
                var manager = GameManager.instance;
                var hero = HeroController.instance;
                if (!Playable(manager, hero) || Time.timeScale <= 0f)
                {
                    Notify("请在可以操控角色时按 F8");
                    return;
                }
                if (textures.Count == 0) LoadTextures();
                sourceScene = manager.sceneName;
                LocateHero(hero);
                oldScale = Time.timeScale;
                oldCursor = Cursor.visible;
                oldLock = Cursor.lockState;
                input = InputHandler.Instance;
                oldInput = input != null && input.acceptingInput;
                visible = true;
                if (oldInput) input.StopAcceptingInput();
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                pointer = previousMouse = MouseOnScreen();
                keyboardAim = false;
                noticeUntil = 0;
            }
            catch (Exception error)
            {
                Close();
                Logger.LogError(error);
                Notify("地图打开失败，详情见 BepInEx 日志");
            }
        }

        private bool StillHere()
        {
            var manager = GameManager.instance;
            return manager != null && manager.sceneName == sourceScene && !manager.IsInSceneTransition
                && !manager.IsGamePaused() && HeroController.instance != null && !HeroController.instance.cState.dead;
        }

        private void LoadTextures()
        {
            try
            {
                foreach (var tile in atlas.Tiles)
                {
                    var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    textures.Add(texture);
                    if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(Path.Combine(directory, tile.File)), true))
                        throw new InvalidDataException(tile.File);
                    texture.wrapMode = TextureWrapMode.Clamp;
                }
            }
            catch
            {
                ClearTextures();
                atlas = null;
                throw;
            }
        }

        private void ClearTextures()
        {
            foreach (var texture in textures) Destroy(texture);
            textures.Clear();
        }

        private void Close()
        {
            if (!visible) return;
            visible = false;
            panButton = -1;
            if (Time.timeScale == 0f) Time.timeScale = oldScale;
            Cursor.lockState = oldLock;
            Cursor.visible = oldCursor;
            if (oldInput && input != null) input.StartAcceptingInput();
        }

        private void OnApplicationFocus(bool focused) { if (!focused) Close(); }
        private void OnDisable() => Close();

        private void OnDestroy()
        {
            Close();
            cursorHooks.UnpatchSelf();
            lifetime.Cancel();
            ClearTextures();
        }

        private IEnumerator Warp(Destination target)
        {
            travelling = true;
            try
            {
                yield return null;
                var manager = GameManager.instance;
                if (!StillHere() || !Playable(manager, HeroController.instance))
                {
                    Notify("角色暂时无法传送");
                    yield break;
                }
                string scene = target.Room.RawScene;
                bool crossing = !string.Equals(manager.sceneName, scene, StringComparison.OrdinalIgnoreCase);
                if (crossing)
                {
                    if (string.IsNullOrEmpty(target.Room.EntryGate) || (manager.LastSceneLoad != null && !manager.LastSceneLoad.IsFinished))
                    {
                        Notify("请等待场景加载完成后再试");
                        yield break;
                    }
                    Notify($"正在前往 {target.Room.Zh} · {scene}");
                    manager.BeginSceneTransition(new GameManager.SceneLoadInfo
                    {
                        SceneName = scene,
                        EntryGateName = target.Room.EntryGate,
                        EntrySkip = true,
                        PreventCameraFadeOut = true,
                        WaitForSceneTransitionCameraFade = false,
                        Visualization = GameManager.SceneLoadVisualizations.Default,
                        AlwaysUnloadUnusedAssets = true
                    });
                    float deadline = Time.realtimeSinceStartup + 20f;
                    do
                    {
                        yield return null;
                        manager = GameManager.instance;
                        if (manager == null || Time.realtimeSinceStartup > deadline)
                        {
                            Notify("传送等待超时，已取消定位");
                            yield break;
                        }
                    } while (manager.IsInSceneTransition || !manager.HasFinishedEnteringScene || HeroController.instance == null);
                }
                var hero = HeroController.instance;
                if (!string.Equals(manager.sceneName, scene, StringComparison.OrdinalIgnoreCase) || hero.cState.dead || hero.DoingHazardRespawn)
                {
                    Notify("场景已改变，已取消定位");
                    yield break;
                }
                if (!TryLanding(hero, target, out Vector2 landing))
                {
                    Notify(crossing ? "目标有障碍，停在房间入口" : "目标有障碍，请换个落点");
                    yield break;
                }
                var body = hero.GetComponent<Rigidbody2D>();
                Transform actor = ((Component)hero).transform;
                var position = new Vector3(landing.x, landing.y, actor.position.z);
                actor.position = position;
                if (body != null)
                {
                    body.position = landing;
                    body.linearVelocity = Vector2.zero;
                }
                protect?.Invoke(hero, new object[] { 2.5f });
                Notify($"已到达 {target.Room.Zh} · {scene}");
                Logger.LogInfo($"SilkWarp: {scene} ({landing.x:F1}, {landing.y:F1})");
            }
            finally { travelling = false; }
        }

        private static bool TryLanding(HeroController hero, Destination target, out Vector2 landing)
        {
            var collider = hero.GetComponent<Collider2D>();
            Vector2 size = new Vector2(0.8f, 1.8f);
            Vector2 offset = Vector2.zero;
            if (collider != null && collider.enabled && collider.bounds.size.y > 0.5f)
            {
                size = collider.bounds.size;
                offset = collider.bounds.center - ((Component)hero).transform.position;
            }
            var center = new Vector2(target.WorldX, target.WorldY);
            landing = center - offset;
            const int mask = (1 << 8) | (1 << 25) | (1 << 28) | (1 << 23);
            foreach (var obstacle in Physics2D.OverlapBoxAll(center, size * 0.97f, 0f, mask))
                if (!obstacle.isTrigger || obstacle.GetComponentInParent<DamageHero>() != null) return false;
            return true;
        }
    }
}
