#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class Stage6BNetworkSoak
{
    const string Key = "Runity.Stage6B.NetworkSoak";
    const string PrefabPath = "Assets/Stage6BNetworkFixture.prefab";
    static NetworkManager manager;
    static СетевойОбъект target;
    static string role, folder;
    static int phase;
    static double deadline, phaseTime;
    static Stage6BNetworkSoak() { EditorApplication.update += Tick; }
    static string Arg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        if (i < 0 || i + 1 >= args.Length) throw new Exception("Missing " + name);
        return args[i + 1];
    }
    static void Guard()
    {
        if (!Application.isBatchMode || !Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"))
            throw new Exception("Use isolated batch project");
    }
    public static void Prepare()
    {
        Guard();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            throw new Exception("Fixture already exists");
        var root = new GameObject("Stage6B network fixture");
        try
        {
            var obj = root.AddComponent<СетевойОбъект>();
            obj.событияДляВсех.Add(new События { события = new List<Событие> { default } });
            obj.событияДляВсех.Add(new События { события = new List<Событие> { default } });
            if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new Exception("Prefab save failed");
        }
        finally { Object.DestroyImmediate(root); }
    }
    public static void Run()
    {
        Guard();
        role = Arg("-stageRole"); folder = Arg("-stageExchange");
        if (role != "server" && role != "client") throw new Exception("Invalid role");
        SessionState.SetString(Key + ".role", role);
        SessionState.SetString(Key + ".folder", folder);
        SessionState.SetInt(Key, 1);
        EditorApplication.isPlaying = true;
    }
    static string FileAt(string name) => Path.Combine(folder, name);
    static void Signal(string name) => File.WriteAllText(FileAt(name), "ready");
    static bool Seen(string name) => File.Exists(FileAt(name));
    static void Next(int n) { phase = n; phaseTime = EditorApplication.timeSinceStartup; }
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    static string[] Calls()
    {
        return ТрассаСобытий.Снимок().Where(r => r.владелец == target && r.этап == "Вызов")
            .Select(r => r.событие).ToArray();
    }
    static NetworkManager host, client;
    static СетевойОбъект hostTarget, clientTarget;
    static int bothPhase, soakSent, soakReceived;
    static double bothDeadline, bothTime;
    public static void RunBoth()
    {
        Guard(); SessionState.SetInt(Key + ".both", 1); EditorApplication.isPlaying = true;
    }
    static void Both()
    {
        NetworkManager Create(string name, GameObject prefab)
        {
            var root = new GameObject(name);
            var transport = root.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 18763, "127.0.0.1");
            var manager = root.AddComponent<NetworkManager>();
                manager.NetworkConfig = new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = false;
            manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = prefab });
            return manager;
        }
        string[] Events(СетевойОбъект owner) => ТрассаСобытий.Снимок()
            .Where(r => r.владелец == owner && r.этап == "Вызов").Select(r => r.событие).ToArray();
        void Advance(int n) { bothPhase = n; bothTime = EditorApplication.timeSinceStartup; }
        try
        {
            if (bothPhase == 0)
            {
                bothDeadline = EditorApplication.timeSinceStartup + 130;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                Check(prefab != null, "Missing prefab");
                host = Create("Host", prefab); client = Create("Client", prefab);
                host.SetSingleton(); Check(host.StartHost(), "Host failed");
                client.SetSingleton(); Check(client.StartClient(), "Client failed");
                host.SetSingleton(); ТрассаСобытий.Очистить(); ТрассаСобытий.Включена = true;
                Advance(1);
            }
            Check(EditorApplication.timeSinceStartup < bothDeadline, "Loopback timeout phase " + bothPhase);
            if (bothPhase == 1 && host.ConnectedClientsIds.Count >= 2)
            {
                host.SetSingleton();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                var go = Object.Instantiate(prefab); go.GetComponent<NetworkObject>().Spawn();
                hostTarget = go.GetComponent<СетевойОбъект>(); Advance(2);
            }
            if (bothPhase == 2 && client.SpawnManager != null && client.SpawnManager.SpawnedObjects.Count > 0)
            {
                clientTarget = client.SpawnManager.SpawnedObjects.Values.First().GetComponent<СетевойОбъект>();
                Check(clientTarget != null, "Client target missing");
                host.SetSingleton(); hostTarget.ВызватьУВсех(0); hostTarget.ВызватьУВсех(1); Advance(3);
            }
            if (bothPhase == 3 && Events(hostTarget).Length >= 2 && Events(clientTarget).Length >= 2)
            {
                foreach (var owner in new[] { hostTarget, clientTarget })
                {
                    var calls = Events(owner);
                    Check(calls[0].StartsWith("События для всех / 0/") && calls[1].StartsWith("События для всех / 1/"),
                        "Order mismatch: " + string.Join(",", calls));
                    owner.событияДляВсех.Add(new События { события = new List<Событие> { default } });
                }
                host.SetSingleton(); hostTarget.ВызватьУВсех(2); Advance(4);
            }
            if (bothPhase == 4 && Events(hostTarget).Length >= 3 && Events(clientTarget).Length >= 3)
            {
                foreach (var owner in new[] { hostTarget, clientTarget })
                {
                    Check(Events(owner)[2].StartsWith("События для всех / 2/"), "Append index mismatch");
                    owner.событияДляВсех.RemoveAt(2);
                }
                host.SetSingleton(); hostTarget.ВызватьУВсех(2); Advance(5);
            }
            if (bothPhase == 5 && EditorApplication.timeSinceStartup - bothTime > 2)
            {
                Check(Events(hostTarget).Length == 3 && Events(clientTarget).Length == 3, "Removed index dispatched");
                Debug.Log("RUNITY_NETWORK_LOOPBACK_PASS two managers, UDP, ordered 0,1 appended 2 removed 2");
                ТрассаСобытий.Очистить();
                Advance(6);

            }

            if (bothPhase == 6)
            {
                double elapsed = EditorApplication.timeSinceStartup - bothTime;
                Check(host.IsListening && client.IsConnectedClient, "UDP disconnected during soak");
                if (soakReceived < soakSent)
                {
                    var hostCalls = Events(hostTarget);
                    var clientCalls = Events(clientTarget);
                    Check(hostCalls.Length <= 1 && clientCalls.Length <= 1, "Duplicate soak dispatch");
                    if (hostCalls.Length == 1 && clientCalls.Length == 1)
                    {
                        string prefix = "События для всех / " + (soakReceived % 2) + "/";
                        Check(hostCalls[0].StartsWith(prefix) && clientCalls[0].StartsWith(prefix), "Soak order mismatch at " + soakReceived);
                        soakReceived++;
                        ТрассаСобытий.Очистить();
                    }
                }
                if (soakReceived == soakSent && soakSent < 60 && elapsed >= soakSent + 1)
                {
                    host.SetSingleton();
                    hostTarget.ВызватьУВсех(soakSent % 2);
                    soakSent++;
                }
                if (elapsed < 62 || soakReceived < 60) return;
                Debug.Log("RUNITY_NETWORK_SOAK_PASS 60 ordered UDP events over 62 seconds");
                FinishBoth(0);
            }
        }
        catch (Exception e) { Debug.LogException(e); Debug.LogError("RUNITY_NETWORK_LOOPBACK_FAIL " + bothPhase); FinishBoth(1); }
    }
    static void FinishBoth(int code)
    {
        SessionState.SetInt(Key + ".both", 0);
        if (client != null && client.IsListening) client.Shutdown();
        if (host != null && host.IsListening) host.Shutdown();
        ТрассаСобытий.Включена = false; ТрассаСобытий.Очистить();
        EditorApplication.isPlaying = false;
        EditorApplication.delayCall += () => EditorApplication.Exit(code);
    }
    static void Tick()
    {
        if (SessionState.GetInt(Key + ".both", 0) == 1 && EditorApplication.isPlaying) { Both(); return; }
        if (SessionState.GetInt(Key, 0) != 1 || !EditorApplication.isPlaying) return;
        try
        {
            if (phase == 0)
            {
                role = SessionState.GetString(Key + ".role", "");
                folder = SessionState.GetString(Key + ".folder", "");
                deadline = EditorApplication.timeSinceStartup + 45;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                Check(prefab != null, "Missing prefab");
                var root = new GameObject("Network manager " + role);
                var transport = root.AddComponent<UnityTransport>();
                transport.SetConnectionData("127.0.0.1", 18763, "127.0.0.1");
                manager = root.AddComponent<NetworkManager>();
                manager.NetworkConfig = new NetworkConfig();
                manager.NetworkConfig.NetworkTransport = transport;
                manager.NetworkConfig.EnableSceneManagement = false;
                manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = prefab });
                ТрассаСобытий.Очистить(); ТрассаСобытий.Включена = true;
                Check(role == "server" ? manager.StartHost() : manager.StartClient(), "Start failed");
                if (role == "server") Signal("listening");
                Next(1);
            }
            Check(EditorApplication.timeSinceStartup < deadline, "Network timeout in phase " + phase);
            if (phase == 1)
            {
                if (role == "server" && manager.ConnectedClientsIds.Count >= 2)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                    var go = Object.Instantiate(prefab);
                    go.GetComponent<NetworkObject>().Spawn();
                    target = go.GetComponent<СетевойОбъект>();
                    Signal("spawned"); Next(2);
                }
                else if (role == "client" && manager.SpawnManager != null && manager.SpawnManager.SpawnedObjects.Count > 0)
                {
                    target = manager.SpawnManager.SpawnedObjects.Values.First().GetComponent<СетевойОбъект>();
                    Check(target != null, "Remote wrapper missing"); Signal("clientSpawn"); Next(2);
                }
            }
            if (phase == 2 && role == "server" && Seen("clientSpawn"))
            {
                target.ВызватьУВсех(0); target.ВызватьУВсех(1);
                Next(3);
            }
            if (phase == 2 && role == "client" && Calls().Length >= 2) Next(3);
            if (phase == 3 && Calls().Length >= 2)
            {
                var calls = Calls();
                Check(calls[0].StartsWith("События для всех / 0/") && calls[1].StartsWith("События для всех / 1/"),
                    "Index order mismatch " + string.Join(",", calls));
                target.событияДляВсех.Add(new События { события = new List<Событие> { default } });
                Signal(role + "added"); Next(4);
            }
            if (phase == 4 && role == "server" && Seen("clientadded"))
            {
                target.ВызватьУВсех(2); Next(5);
            }
            if (phase == 4 && role == "client") Next(5);
            if (phase == 5 && Calls().Length >= 3)
            {
                Check(Calls()[2].StartsWith("События для всех / 2/"), "Append index mismatch");
                target.событияДляВсех.RemoveAt(2);
                Signal(role + "removed"); Next(6);
            }
            if (phase == 6 && role == "server" && Seen("clientremoved"))
            {
                target.ВызватьУВсех(2); Next(7);
            }
            if (phase == 6 && role == "client") Next(7);
            if (phase == 7 && EditorApplication.timeSinceStartup - phaseTime > 2)
            {
                Check(Calls().Length == 3, "Removed index dispatched");
                Signal(role + "done"); Next(8);
            }
            if (phase == 8 && Seen("serverdone") && Seen("clientdone"))
            {
                Debug.Log("RUNITY_NETWORK_PASS " + role + " ordered 0,1 appended 2 removed 2");
                SessionState.SetInt(Key, 0); manager.Shutdown();
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e); Debug.LogError("RUNITY_NETWORK_FAIL " + role + " phase " + phase);
            SessionState.SetInt(Key, 0);
            if (manager != null && manager.IsListening) manager.Shutdown();
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(1);
        }
    }
}
#endif
