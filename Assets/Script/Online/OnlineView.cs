using System.Collections.Generic;
using Script.SelectPage;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DreamNet
{
    public sealed class OnlineView : MonoBehaviour
    {
        public bool ReturnToMenu { get; private set; }
        public PlaySession Session { get; private set; }
        public Room Room => Session?.Local;
        public bool InLobby { get; private set; }
        private DuelScreen screen;
        private LobbyView lobby;
        private GameObject menu;
        private bool background, visible;
        private CursorLockMode cursorLock;
        private double previous;
        internal static bool LocalPairPending { get; private set; }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static int localPairPort;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void PrepareLocalPair()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int index = System.Array.IndexOf(args, "-dreamLocalPair");
            if (index < 0 || index + 1 >= args.Length || !ushort.TryParse(args[index + 1], out ushort port)) return;
            localPairPort = port;
            LocalPairPending = true;
            Application.runInBackground = true;
        }

        private void OpenLocalPair()
        {
            LocalPairPending = false;
            bool host = localPairPort == 0;
            screen.Name = host ? "左窗玩家" : "右窗玩家";
            if (!Session.OpenLocalWindow(screen.Name, localPairPort)) return;
            if (host)
            {
                try
                {
                    string folder = System.IO.Path.GetDirectoryName(Application.dataPath);
                    string log = System.IO.Path.Combine(folder, "Window2.log");
                    var info = new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = System.IO.Path.Combine(folder, "DreamOnline3D.exe"),
                        WorkingDirectory = folder,
                        UseShellExecute = false,
                        Arguments = $"-dreamLocalPair {Room.Port} -screen-fullscreen 0 -screen-width 800 -screen-height 450 -logFile \"{log}\""
                    };
                    using (var player = System.Diagnostics.Process.Start(info))
                    {
                        if (player == null) throw new System.InvalidOperationException("无法启动右窗");
                    }
                    Debug.Log("[DreamNet] 本机房间已开启，等待右窗加入。");
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("[DreamNet] 双窗启动失败：" + ex.Message);
                    Room.LeaveWithError("未能启动右窗，请保留完整试玩包后重新双开。");
                    return;
                }
            }
            StartCoroutine(ArrangeLocalWindow(host));
        }

        private static System.Collections.IEnumerator ArrangeLocalWindow(bool host)
        {
            var display = Screen.mainWindowDisplayInfo;
            var area = display.workArea;
            if (area.width <= 0 || area.height <= 0) yield break;
            int unit = Mathf.Clamp(Mathf.Min((area.width - 64) / 32, (area.height - 64) / 9), 30, 50);
            int width = unit * 16, height = unit * 9;
            if (Screen.width != width || Screen.height != height)
            {
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
                yield return null;
            }
            int x = host ? Mathf.Max(8, area.width / 2 - width - 14) : Mathf.Min(area.width - width - 8, area.width / 2 + 14);
            int y = Mathf.Max(32, (area.height - height) / 2);
            yield return Screen.MoveMainWindowTo(display, new Vector2Int(area.x + x, area.y + y));
        }
#endif

        private List<MenuOption> characters, weapons;
        private MenuPage personalPage;
        private SelectionMenu selection;
        private int selectionRound, selectionSeat;
        private int closedAt = -1;

        private bool ValidSelection(int character, int weapon)
        {
            return characters.Exists(x => x.Id == character) && weapons.Exists(x => x.Id == weapon);
        }

        private string DescribeSelection(Runner player)
        {
            var character = characters.Find(x => x.Id == player.CharacterId);
            var weapon = weapons.Find(x => x.Id == player.WeaponId);
            return character == null || weapon == null ? "配置不可用" : character.Title + "    /    " + weapon.Title;
        }

        public void OpenLoadout()
        {
            if (selection != null || !InLobby || ReturnToMenu || lobby == null ||
                Room?.Game?.State != Phase.Lobby || Room.Me == null || Room.SelectionPending) return;
            selectionSeat = Room.LocalId;
            selectionRound = Room.Game.Round;
            var role = new ChoiceRow(Choice.Character, characters, Room.Me.CharacterId, Room.Me.Team == Side.Demon);
            var equipment = new ChoiceRow(Choice.Weapon, weapons, Room.Me.WeaponId);
            // Only the scene canvas is suspended. The persistent session continues to pump.
            lobby.gameObject.SetActive(false);
            try
            {
                personalPage = MenuPage.Overlay();
                selection = new SelectionMenu(personalPage, new[] { role, equipment }, () =>
                {
                    if (CanEdit() && !Room.SelectLoadout(role.Current.Id, equipment.Current.Id))
                        Debug.LogWarning("[DreamNet] 当前选择未生效，请检查房间状态。");
                    CloseLoadout();
                }, CloseLoadout, $"P{selectionSeat}  ·  {Labels.Team(Room.Me.Team)}");
            }
            catch
            {
                CloseLoadout();
                throw;
            }
        }

        private bool CanEdit() => InLobby && Room?.Game?.State == Phase.Lobby && Room.Me != null &&
            Room.Game.Round == selectionRound && Room.LocalId == selectionSeat;

        private void CloseLoadout()
        {
            selection = null;
            closedAt = Time.frameCount;
            if (personalPage != null)
            {
                personalPage.gameObject.SetActive(false);
                Destroy(personalPage.gameObject);
            }
            personalPage = null;
            if (InLobby && !ReturnToMenu && lobby != null)
            {
                lobby.Refresh();
                lobby.gameObject.SetActive(true);
            }
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            background = Application.runInBackground;
            visible = Cursor.visible;
            cursorLock = Cursor.lockState;
            Application.runInBackground = true;
            characters = MenuOption.Options(Choice.Character, true);
            weapons = MenuOption.Options(Choice.Weapon, true);
            Session = new PlaySession(message => Debug.Log(message), true, ValidSelection);
            screen = new DuelScreen(Session, () =>
            {
                ReturnToMenu = true;
                if (lobby != null) lobby.gameObject.SetActive(false);
            })
            {
                OpenLoadout = OpenLoadout, LoadoutTitle = DescribeSelection
            };
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (LocalPairPending) OpenLocalPair();
#endif
            previous = Time.realtimeSinceStartupAsDouble;
        }

        public void ShowLobby()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (lobby != null || ReturnToMenu) return;

            foreach (var owner in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                var main = owner.GetComponentInChildren<MainMenuView>();
                if (main == null) continue;
                menu = main.GetComponent<Canvas>().rootCanvas.gameObject;
                menu.SetActive(false);
                break;
            }
            var page = MenuPage.Overlay("OnlineLobby");
            lobby = page.GetComponent<LobbyView>();
            InLobby = true;
            lobby.Bind(page, Session, screen);
        }

        private void ReleaseLobby()
        {
            InLobby = false;
            CloseLoadout();
            if (lobby != null)
            {
                lobby.gameObject.SetActive(false);
                Destroy(lobby.gameObject);
            }
            lobby = null;
        }

        public void HideLobby()
        {
            ReleaseLobby();
            menu = null;
        }

        private void Update()
        {
            if (Session == null || ReturnToMenu) return;
            double now = Time.realtimeSinceStartupAsDouble;
            Session.Pump(now - previous, default, default);
            previous = now;
            if (selection != null)
            {
                if (CanEdit()) selection.Tick();
                else CloseLoadout();
                return;
            }
            if (!InLobby || lobby == null) return;
            if (closedAt != Time.frameCount && Input.GetKeyDown(KeyCode.Escape)) screen.Escape();
            if (!ReturnToMenu) lobby.Refresh();
        }

        public void Shutdown()
        {
            ReleaseLobby();
            if (Session == null) return;
            Session.Dispose();
            Session = null;
            if (menu != null) menu.SetActive(true);
            Cursor.lockState = cursorLock;
            Cursor.visible = visible;
            Application.runInBackground = background;
        }

        private void OnDestroy() { Shutdown(); }
    }
}
