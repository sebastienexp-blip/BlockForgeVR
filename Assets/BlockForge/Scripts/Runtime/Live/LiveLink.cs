using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>Message échangé avec le pont Termux (JSON à plat, champs absents = valeur par défaut).</summary>
    [Serializable]
    public sealed class LiveMsg
    {
        public string t;      // type : chat, gift, like, follow, share, join, act, cfg, status, sub
        public string n;      // pseudo affiché
        public string u;      // identifiant TikTok (@)
        public string m;      // commentaire
        public string g;      // nom du cadeau
        public int c;         // nombre (cadeaux, likes, quantité d'une action)
        public int d;         // valeur en diamants (jamais affichée)
        public int total;     // total de likes
        public string a;      // action
        public string q;      // paramètre « quoi » de l'action
        public float p;       // puissance
        public float dur;     // durée (s)
        public string x;      // texte libre / détail
        public string s;      // statut
        public string col;    // couleur du message (#RRGGBB)
        public string av;     // photo de profil (chemin sur le pont)
        // configuration de l'affichage (t = cfg)
        public int feed;      // 0 montre, 1 devant les yeux, 2 masqué
        public int lines;
        public bool likes, joins, gifts, follows, tags, alerts, paused;
        public int maxNpc;
        public float size;
    }

    /// <summary>
    /// Lien Wi-Fi avec le pont Termux du téléphone : découverte automatique (annonce UDP du pont, sinon recherche
    /// sur le réseau local), WebSocket, reconnexion automatique. Les messages sont traités sur le fil principal.
    /// </summary>
    public sealed class LiveLink : MonoBehaviour
    {
        public const int WsPort = 8790, UdpPort = 8791;
        public const string Version = "0.27";
        public static LiveLink Instance { get; private set; }

        public static string Status { get; private set; } = "Recherche du pont…";
        public static string BridgeHost { get; private set; } = "";
        public static string TikTokStatus { get; private set; } = "";
        public static bool Connected { get; private set; }
        public static int Received { get; private set; }

        public static event Action<LiveMsg> OnMessage;

        readonly ConcurrentQueue<LiveMsg> _inbox = new ConcurrentQueue<LiveMsg>();
        readonly ConcurrentQueue<string> _outbox = new ConcurrentQueue<string>();
        CancellationTokenSource _cts;
        volatile string _found = "";
        volatile string _status = "Recherche du pont…";
        volatile bool _connected;
        volatile string _tiktok = "";

        public static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("Lien Live TikTok");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<LiveLink>();
            go.AddComponent<LiveActions>();
            LiveFeed.Create();
            LiveRules.Load();
            LivePets.Create();
            LiveBoard.Create();
            LivePantheon.Create();
            LiveEvents.Create();
            OnMessage += LiveRules.Handle;
        }

        void OnEnable()
        {
            _cts = new CancellationTokenSource();
            var tok = _cts.Token;
            Task.Run(() => DiscoverUdp(tok));
            Task.Run(() => MainLoop(tok));
        }

        void OnDisable()
        {
            try { _cts?.Cancel(); } catch { }
        }

        void OnApplicationQuit() { try { _cts?.Cancel(); } catch { } }

        public static void Send(string json) { if (Instance != null && Connected) Instance._outbox.Enqueue(json); }

        public static void Log(string text) => Send("{\"t\":\"log\",\"x\":\"" + Escape(text) + "\"}");

        static string Escape(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");

        /// <summary>Pour les captures et le mode démo : injecte un message comme s'il venait du pont.</summary>
        public static void Inject(LiveMsg m) { if (Instance != null) Instance._inbox.Enqueue(m); }

        void Update()
        {
            Status = _status; Connected = _connected; BridgeHost = _found; TikTokStatus = _tiktok;
            int n = 0;
            while (n++ < 40 && _inbox.TryDequeue(out var m))
            {
                Received++;
                if (m.t == "status") { _tiktok = m.s + (string.IsNullOrEmpty(m.x) ? "" : " (" + m.x + ")"); }
                try { OnMessage?.Invoke(m); }
                catch (Exception e) { Debug.LogWarning("[Live] " + e); }
            }
        }

        // ───────────── découverte ─────────────
        async Task DiscoverUdp(CancellationToken tok)
        {
            UdpClient udp = null;
            try
            {
                udp = new UdpClient();
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, UdpPort));
                udp.EnableBroadcast = true;
                while (!tok.IsCancellationRequested)
                {
                    var r = await udp.ReceiveAsync();
                    var txt = Encoding.UTF8.GetString(r.Buffer);
                    if (txt.StartsWith("BFLIVE")) _found = r.RemoteEndPoint.Address.ToString();
                }
            }
            catch (Exception e) { Debug.Log("[Live] Annonces UDP indisponibles : " + e.Message); }
            finally { try { udp?.Close(); } catch { } }
        }

        static string LocalIPv4()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
                        {
                            var s = a.Address.ToString();
                            if (s.StartsWith("192.168.") || s.StartsWith("10.") || s.StartsWith("172.")) return s;
                        }
                }
            }
            catch { }
            return "";
        }

        /// <summary>Si les annonces UDP ne passent pas : on essaie le port du pont sur tout le réseau local (/24).</summary>
        async Task<string> ScanSubnet(CancellationToken tok)
        {
            var me = LocalIPv4();
            if (string.IsNullOrEmpty(me)) return "";
            var pre = me.Substring(0, me.LastIndexOf('.') + 1);
            string hit = "";
            var tasks = new Task[254];
            for (int i = 1; i <= 254; i++)
            {
                var host = pre + i;
                tasks[i - 1] = Task.Run(async () =>
                {
                    if (host == me || hit != "") return;
                    try
                    {
                        using (var c = new TcpClient())
                        {
                            var t = c.ConnectAsync(host, WsPort);
                            if (await Task.WhenAny(t, Task.Delay(700, tok)) == t && c.Connected) hit = host;
                        }
                    }
                    catch { }
                });
            }
            try { await Task.WhenAll(tasks); } catch { }
            return hit;
        }

        // ───────────── connexion ─────────────
        async Task MainLoop(CancellationToken tok)
        {
            float lastScan = -999f;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!tok.IsCancellationRequested)
            {
                string host = _found;
                if (string.IsNullOrEmpty(host) && Settings.LiveHost.Length > 0) host = Settings.LiveHost;
                if (string.IsNullOrEmpty(host) && sw.Elapsed.TotalSeconds - lastScan > 12f)
                {
                    lastScan = (float)sw.Elapsed.TotalSeconds;
                    _status = "Recherche du pont sur le Wi-Fi…";
                    host = await ScanSubnet(tok);
                    if (host != "") _found = host;
                }
                if (string.IsNullOrEmpty(host) || !Settings.LiveEnabled)
                {
                    _status = Settings.LiveEnabled ? "Pont introuvable : lance « bfl » dans Termux (même Wi-Fi)" : "Mode Live désactivé";
                    await Task.Delay(2000);
                    continue;
                }
                await RunSocket(host, tok);
                _connected = false;
                await Task.Delay(2500);
            }
        }

        async Task RunSocket(string host, CancellationToken tok)
        {
            using (var ws = new ClientWebSocket())
            {
                try
                {
                    _status = "Connexion à " + host + "…";
                    var cts = CancellationTokenSource.CreateLinkedTokenSource(tok);
                    cts.CancelAfter(6000);
                    await ws.ConnectAsync(new Uri("ws://" + host + ":" + WsPort + "/"), cts.Token);
                }
                catch (Exception e)
                {
                    _status = "Pont injoignable (" + host + ") : " + e.Message;
                    _found = "";
                    return;
                }
                _connected = true;
                _status = "Connecté au pont " + host;
                _outbox.Enqueue("{\"t\":\"hello\",\"x\":\"BlockForge VR " + Version + "\"}");
                var sendTask = Task.Run(async () =>
                {
                    while (ws.State == WebSocketState.Open && !tok.IsCancellationRequested)
                    {
                        while (_outbox.TryDequeue(out var o))
                        {
                            var b = Encoding.UTF8.GetBytes(o);
                            try { await ws.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, tok); } catch { break; }
                        }
                        await Task.Delay(50);
                    }
                });
                var buf = new byte[64 * 1024];
                var sb = new StringBuilder();
                try
                {
                    while (ws.State == WebSocketState.Open && !tok.IsCancellationRequested)
                    {
                        var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), tok);
                        if (r.MessageType == WebSocketMessageType.Close) break;
                        sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
                        if (!r.EndOfMessage) continue;
                        var json = sb.ToString(); sb.Clear();
                        try
                        {
                            var m = JsonUtility.FromJson<LiveMsg>(json);
                            if (m != null && !string.IsNullOrEmpty(m.t)) _inbox.Enqueue(m);
                        }
                        catch { }
                    }
                }
                catch (Exception e) { _status = "Lien coupé : " + e.Message; }
                _connected = false;
                if (_status.StartsWith("Connecté")) _status = "Lien coupé, reconnexion…";
                try { await sendTask; } catch { }
            }
        }
    }
}
