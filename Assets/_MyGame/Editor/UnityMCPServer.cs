using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class UnityMCPServer
{
    private static HttpListener listener;
    private static Thread serverThread;
    private static bool isRunning = false;
    private const int DEFAULT_PORT = 3456;
    private const string SETTINGS_PATH = "ProjectSettings/McpUnitySettings.json";
    private static int port = DEFAULT_PORT;

    static UnityMCPServer()
    {
        if (ShouldSkipStartup()) return;
        Start();
        EditorApplication.quitting += Stop;
    }

    public static void Start()
    {
        if (isRunning) return;
        port = LoadPortFromSettings();
        listener = new HttpListener();
        listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
        listener.Prefixes.Add("http://localhost:" + port + "/");
        try { listener.Start(); }
        catch (Exception e)
        {
            Debug.LogError("[UnityMCP] Failed to start server on port " + port + ": " + e.Message);
            return;
        }
        isRunning = true;
        serverThread = new Thread(Listen);
        serverThread.IsBackground = true;
        serverThread.Start();
        Debug.Log("[UnityMCP] Server started on port " + port);
    }

    public static void Stop()
    {
        isRunning = false;
        try { listener?.Stop(); listener?.Close(); } catch { }
        try { if (serverThread != null && serverThread.IsAlive) serverThread.Join(250); } catch { }
        Debug.Log("[UnityMCP] Server stopped.");
    }

    private static void Listen()
    {
        while (isRunning)
        {
            try
            {
                var context = listener.GetContext();
                ThreadPool.QueueUserWorkItem(_ => HandleRequest(context));
            }
            catch { }
        }
    }

    private static void HandleRequest(HttpListenerContext context)
    {
        string responseJson = "";
        try
        {
            string body = new StreamReader(context.Request.InputStream).ReadToEnd();
            string path = context.Request.Url.AbsolutePath;

            if (path == "/execute")
            {
                var data = SimpleJson.Parse(body);
                string command = data["command"];
                var args = data.ContainsKey("args") ? SimpleJson.ParseDict(data["args"]) : new Dictionary<string, string>();

                // play_mode and write_script do not mark scene dirty
                bool skipDirty = command == "play_mode" || command == "write_script" || command == "save_scene";

                var operation = RunOnMainThread(() =>
                {
                    string result = ExecuteCommand(command, args);
                    if (!skipDirty)
                        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                    return result;
                });

                responseJson = "{\"success\":" + (operation.success ? "true" : "false") + ",\"result\":\"" + EscapeJson(operation.result) + "\"}";
            }
            else if (path == "/scene_info")
            {
                var operation = RunOnMainThread(GetSceneInfo);
                responseJson = operation.success
                    ? "{\"success\":true,\"result\":" + operation.result + "}"
                    : "{\"success\":false,\"result\":\"" + EscapeJson(operation.result) + "\"}";
            }
            else if (path == "/hierarchy")
            {
                var operation = RunOnMainThread(GetFullHierarchy);
                responseJson = operation.success
                    ? "{\"success\":true,\"result\":" + operation.result + "}"
                    : "{\"success\":false,\"result\":\"" + EscapeJson(operation.result) + "\"}";
            }
            else if (path == "/ping")
            {
                responseJson = "{\"success\":true,\"result\":\"Unity MCP Server running\"}";
            }
            else
            {
                responseJson = "{\"success\":false,\"result\":\"Unknown endpoint\"}";
            }
        }
        catch (Exception e)
        {
            responseJson = "{\"success\":false,\"result\":\"" + EscapeJson(e.Message) + "\"}";
        }

        byte[] buffer = Encoding.UTF8.GetBytes(responseJson);
        context.Response.ContentType = "application/json";
        context.Response.ContentLength64 = buffer.Length;
        context.Response.AddHeader("Access-Control-Allow-Origin", "*");
        context.Response.OutputStream.Write(buffer, 0, buffer.Length);
        context.Response.OutputStream.Close();
    }

    private static string ExecuteCommand(string command, Dictionary<string, string> args)
    {
        string Get(string key, string def = "") => args.ContainsKey(key) ? args[key] : def;

        switch (command)
        {
            // ─── GameObject ───────────────────────────────────────────────
            case "create_object":
            {
                var obj = new GameObject(Get("name", "NewObject"));
                if (!string.IsNullOrEmpty(Get("parent")))
                {
                    var parent = GameObject.Find(Get("parent"));
                    if (parent != null) obj.transform.SetParent(parent.transform);
                }
                Undo.RegisterCreatedObjectUndo(obj, "Create " + obj.name);
                return "Created: " + obj.name;
            }

            case "create_primitive":
            {
                PrimitiveType primType = PrimitiveType.Cube;
                switch (Get("type", "cube").ToLower())
                {
                    case "sphere":    primType = PrimitiveType.Sphere; break;
                    case "capsule":   primType = PrimitiveType.Capsule; break;
                    case "cylinder":  primType = PrimitiveType.Cylinder; break;
                    case "plane":     primType = PrimitiveType.Plane; break;
                    case "quad":      primType = PrimitiveType.Quad; break;
                    default:          primType = PrimitiveType.Cube; break;
                }
                var prim = GameObject.CreatePrimitive(primType);
                prim.name = Get("name", primType.ToString());
                if (!string.IsNullOrEmpty(Get("parent")))
                {
                    var parent = GameObject.Find(Get("parent"));
                    if (parent != null) prim.transform.SetParent(parent.transform);
                }
                if (!string.IsNullOrEmpty(Get("x")))
                    prim.transform.position = new Vector3(
                        float.Parse(Get("x", "0")), float.Parse(Get("y", "0")), float.Parse(Get("z", "0")));
                if (!string.IsNullOrEmpty(Get("sx")))
                    prim.transform.localScale = new Vector3(
                        float.Parse(Get("sx", "1")), float.Parse(Get("sy", "1")), float.Parse(Get("sz", "1")));
                Undo.RegisterCreatedObjectUndo(prim, "Create Primitive");
                return "Created " + primType + ": " + prim.name;
            }

            case "delete_object":
            {
                var obj = GameObject.Find(Get("name"));
                if (obj == null) return "Not found: " + Get("name");
                Undo.DestroyObjectImmediate(obj);
                return "Deleted: " + Get("name");
            }

            case "rename":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj, "Rename");
                obj.name = Get("newname");
                return "Renamed to " + Get("newname");
            }

            case "duplicate":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                var copy = UnityEngine.Object.Instantiate(obj);
                copy.name = Get("newname", obj.name + "_Copy");
                copy.transform.SetParent(obj.transform.parent);
                Undo.RegisterCreatedObjectUndo(copy, "Duplicate");
                return "Duplicated: " + copy.name;
            }

            case "set_active":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                bool active = Get("active", "true").ToLower() == "true";
                Undo.RecordObject(obj, "Set Active");
                obj.SetActive(active);
                return Get("target") + " active = " + active;
            }

            case "set_tag":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj, "Set Tag");
                obj.tag = Get("tag", "Untagged");
                return "Tag set: " + obj.tag;
            }

            case "set_layer":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                int layer = LayerMask.NameToLayer(Get("layer"));
                if (layer < 0) return "Layer not found: " + Get("layer");
                Undo.RecordObject(obj, "Set Layer");
                obj.layer = layer;
                return "Layer set to " + Get("layer");
            }

            case "set_parent":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                string parentName = Get("parent");
                if (string.IsNullOrEmpty(parentName))
                {
                    Undo.SetTransformParent(obj.transform, null, "Unparent");
                    return Get("target") + " unparented";
                }
                var parent = GameObject.Find(parentName);
                if (parent == null) return "Parent not found: " + parentName;
                Undo.SetTransformParent(obj.transform, parent.transform, "Set Parent");
                return Get("target") + " parent set to " + parentName;
            }

            // ─── Transform ───────────────────────────────────────────────
            case "set_position":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj.transform, "Set Position");
                obj.transform.position = new Vector3(
                    float.Parse(Get("x", "0")), float.Parse(Get("y", "0")), float.Parse(Get("z", "0")));
                return "Position set for " + Get("target");
            }

            case "set_rotation":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj.transform, "Set Rotation");
                obj.transform.eulerAngles = new Vector3(
                    float.Parse(Get("x", "0")), float.Parse(Get("y", "0")), float.Parse(Get("z", "0")));
                return "Rotation set for " + Get("target");
            }

            case "set_scale":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj.transform, "Set Scale");
                obj.transform.localScale = new Vector3(
                    float.Parse(Get("x", "1")), float.Parse(Get("y", "1")), float.Parse(Get("z", "1")));
                return "Scale set for " + Get("target");
            }

            case "get_transform":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                var t = obj.transform;
                return string.Format(
                    "pos({0},{1},{2}) rot({3},{4},{5}) scale({6},{7},{8})",
                    t.position.x, t.position.y, t.position.z,
                    t.eulerAngles.x, t.eulerAngles.y, t.eulerAngles.z,
                    t.localScale.x, t.localScale.y, t.localScale.z);
            }

            // ─── Components ───────────────────────────────────────────────
            case "add_component":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Type type = GetTypeByName(Get("component"));
                if (type == null) return "Component not found: " + Get("component");
                Undo.AddComponent(obj, type);
                return "Added " + Get("component") + " to " + Get("target");
            }

            case "remove_component":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Type type = GetTypeByName(Get("component"));
                if (type == null) return "Component not found: " + Get("component");
                var comp = obj.GetComponent(type);
                if (comp == null) return "Component not on object";
                Undo.DestroyObjectImmediate(comp);
                return "Removed " + Get("component") + " from " + Get("target");
            }

            case "get_components":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                var comps = obj.GetComponents<Component>();
                var names = new List<string>();
                foreach (var c in comps) names.Add(c.GetType().Name);
                return string.Join(", ", names);
            }

            case "set_field":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Type type = GetTypeByName(Get("component"));
                if (type == null) return "Component not found: " + Get("component");
                var comp = obj.GetComponent(type);
                if (comp == null) return "Component not on object";
                var so = new SerializedObject(comp);
                var prop = so.FindProperty(Get("field"));
                if (prop == null) return "Field not found: " + Get("field");
                SetSerializedProperty(prop, Get("value"));
                so.ApplyModifiedProperties();
                return "Set " + Get("target") + "." + Get("component") + "." + Get("field") + " = " + Get("value");
            }

            case "get_field":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Type type = GetTypeByName(Get("component"));
                if (type == null) return "Component not found: " + Get("component");
                var comp = obj.GetComponent(type);
                if (comp == null) return "Component not on object";
                var so = new SerializedObject(comp);
                var prop = so.FindProperty(Get("field"));
                if (prop == null) return "Field not found: " + Get("field");
                return GetSerializedPropertyValue(prop);
            }

            case "get_all_fields":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Type type = GetTypeByName(Get("component"));
                if (type == null) return "Component not found: " + Get("component");
                var comp = obj.GetComponent(type);
                if (comp == null) return "Component not on object";
                var so = new SerializedObject(comp);
                var iter = so.GetIterator();
                var sb = new StringBuilder();
                if (iter.NextVisible(true))
                {
                    do
                    {
                        if (iter.name == "m_Script") continue;
                        sb.Append(iter.name + " (" + iter.propertyType + ") = " + GetSerializedPropertyValue(iter) + "\n");
                    } while (iter.NextVisible(false));
                }
                return sb.ToString().TrimEnd();
            }

            // ─── Find ─────────────────────────────────────────────────────
            case "find_by_tag":
            {
                var objs = GameObject.FindGameObjectsWithTag(Get("tag"));
                if (objs.Length == 0) return "None found with tag: " + Get("tag");
                var names = new List<string>();
                foreach (var o in objs) names.Add(o.name);
                return string.Join(", ", names);
            }

            case "find_by_component":
            {
                Type type = GetTypeByName(Get("component"));
                if (type == null) return "Component not found: " + Get("component");
                var objs = UnityEngine.Object.FindObjectsOfType(type);
                if (objs.Length == 0) return "None found with component: " + Get("component");
                var names = new List<string>();
                foreach (var o in objs) names.Add(((Component)o).gameObject.name);
                return string.Join(", ", names);
            }

            // ─── Prefabs ──────────────────────────────────────────────────
            case "instantiate_prefab":
            {
                string assetPath = Get("path");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null) return "Prefab not found at: " + assetPath;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                if (!string.IsNullOrEmpty(Get("name"))) instance.name = Get("name");
                if (!string.IsNullOrEmpty(Get("parent")))
                {
                    var parent = GameObject.Find(Get("parent"));
                    if (parent != null) instance.transform.SetParent(parent.transform);
                }
                if (!string.IsNullOrEmpty(Get("x")))
                    instance.transform.position = new Vector3(
                        float.Parse(Get("x", "0")), float.Parse(Get("y", "0")), float.Parse(Get("z", "0")));
                Undo.RegisterCreatedObjectUndo(instance, "Instantiate Prefab");
                return "Instantiated: " + instance.name;
            }

            case "create_prefab":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                string savePath = Get("path");
                if (string.IsNullOrEmpty(savePath))
                    savePath = "Assets/_MyGame/Prefabs/" + obj.name + ".prefab";
                string dir = Path.GetDirectoryName(savePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                PrefabUtility.SaveAsPrefabAssetAndConnect(obj, savePath, InteractionMode.UserAction);
                AssetDatabase.Refresh();
                return "Prefab saved: " + savePath;
            }

            case "unpack_prefab":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                if (!PrefabUtility.IsPartOfPrefabInstance(obj)) return Get("target") + " is not a prefab instance";
                PrefabUtility.UnpackPrefabInstance(obj, PrefabUnpackMode.Completely, InteractionMode.UserAction);
                return "Unpacked: " + Get("target");
            }

            case "list_prefabs":
            {
                string folder = Get("folder", "Assets");
                var guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
                var paths = new List<string>();
                foreach (var g in guids) paths.Add(AssetDatabase.GUIDToAssetPath(g));
                return paths.Count == 0 ? "No prefabs found" : string.Join("\n", paths);
            }

            // ─── Play Mode ────────────────────────────────────────────────
            case "play_mode":
            {
                string action = Get("action", "enter").ToLower();
                switch (action)
                {
                    case "enter":
                        if (EditorApplication.isPlaying) return "Already in play mode";
                        EditorApplication.isPlaying = true;
                        return "Entering play mode";
                    case "exit":
                        if (!EditorApplication.isPlaying) return "Not in play mode";
                        EditorApplication.isPlaying = false;
                        return "Exiting play mode";
                    case "pause":
                        if (!EditorApplication.isPlaying) return "Not in play mode";
                        EditorApplication.isPaused = true;
                        return "Paused";
                    case "resume":
                        if (!EditorApplication.isPlaying) return "Not in play mode";
                        EditorApplication.isPaused = false;
                        return "Resumed";
                    case "toggle":
                        EditorApplication.isPlaying = !EditorApplication.isPlaying;
                        return "Play mode: " + EditorApplication.isPlaying;
                    case "step":
                        EditorApplication.Step();
                        return "Stepped one frame";
                    case "status":
                        return "isPlaying=" + EditorApplication.isPlaying + " isPaused=" + EditorApplication.isPaused;
                    default:
                        return "Unknown action: " + action;
                }
            }

            // ─── Scene ────────────────────────────────────────────────────
            case "save_scene":
            {
                var scene = SceneManager.GetActiveScene();
                EditorSceneManager.SaveScene(scene);
                return "Scene saved: " + scene.name;
            }

            case "load_scene":
            {
                string scenePath = Get("path");
                if (string.IsNullOrEmpty(scenePath))
                {
                    string sceneName = Get("name");
                    var guids = AssetDatabase.FindAssets("t:Scene " + sceneName);
                    if (guids.Length == 0) return "Scene not found: " + sceneName;
                    scenePath = AssetDatabase.GUIDToAssetPath(guids[0]);
                }
                EditorSceneManager.OpenScene(scenePath);
                return "Loaded scene: " + scenePath;
            }

            case "new_scene":
            {
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
                return "New scene created";
            }

            case "scene_status":
            {
                var scene = SceneManager.GetActiveScene();
                return "name=" + scene.name + " path=" + scene.path + " isDirty=" + scene.isDirty + " isLoaded=" + scene.isLoaded;
            }

            // ─── Scripts ──────────────────────────────────────────────────
            case "read_script":
            {
                string assetPath = Get("path");
                string fullPath = Path.Combine(Application.dataPath.Replace("/Assets", ""), assetPath);
                if (!File.Exists(fullPath)) return "File not found: " + assetPath;
                return File.ReadAllText(fullPath);
            }

            case "write_script":
            {
                string assetPath = Get("path");
                string fullPath = Path.Combine(Application.dataPath.Replace("/Assets", ""), assetPath);
                string dir = Path.GetDirectoryName(fullPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(fullPath, Get("content"));
                AssetDatabase.Refresh();
                return "Written: " + assetPath;
            }

            case "list_scripts":
            {
                string folder = Get("folder", "Assets");
                var guids = AssetDatabase.FindAssets("t:MonoScript", new[] { folder });
                var paths = new List<string>();
                foreach (var g in guids) paths.Add(AssetDatabase.GUIDToAssetPath(g));
                return paths.Count == 0 ? "No scripts found" : string.Join("\n", paths);
            }

            // ─── Assets ───────────────────────────────────────────────────
            case "list_assets":
            {
                string folder = Get("folder", "Assets");
                string filter = Get("filter", "");
                var guids = AssetDatabase.FindAssets(filter, new[] { folder });
                var paths = new List<string>();
                foreach (var g in guids) paths.Add(AssetDatabase.GUIDToAssetPath(g));
                return paths.Count == 0 ? "No assets found" : string.Join("\n", paths);
            }

            case "refresh_assets":
            {
                AssetDatabase.Refresh();
                return "AssetDatabase refreshed";
            }

            case "delete_asset":
            {
                string assetPath = Get("path");
                bool deleted = AssetDatabase.DeleteAsset(assetPath);
                return deleted ? "Deleted asset: " + assetPath : "Could not delete: " + assetPath;
            }

            // ─── Undo/Redo ────────────────────────────────────────────────
            case "undo":
            {
                int steps = int.TryParse(Get("steps", "1"), out int s) ? s : 1;
                for (int i = 0; i < steps; i++) Undo.PerformUndo();
                return "Undo x" + steps;
            }

            case "redo":
            {
                int steps = int.TryParse(Get("steps", "1"), out int s) ? s : 1;
                for (int i = 0; i < steps; i++) Undo.PerformRedo();
                return "Redo x" + steps;
            }

            // ─── Editor Utility ───────────────────────────────────────────
            case "focus_object":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Selection.activeGameObject = obj;
                SceneView.FrameLastActiveSceneView();
                return "Focused: " + Get("target");
            }

            case "select_object":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Selection.activeGameObject = obj;
                return "Selected: " + Get("target");
            }

            case "log":
            {
                string level = Get("level", "info").ToLower();
                string msg = Get("message");
                if (level == "warn") Debug.LogWarning("[MCP] " + msg);
                else if (level == "error") Debug.LogError("[MCP] " + msg);
                else Debug.Log("[MCP] " + msg);
                return "Logged";
            }

            default:
                return "Unknown command: " + command;
        }
    }

    // ─── Scene Info ───────────────────────────────────────────────────────────

    private static string GetSceneInfo()
    {
        var sb = new StringBuilder();
        sb.Append("[");
        bool first = true;
        var allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();
        foreach (var obj in allObjects)
        {
            if (obj.transform.parent != null) continue;
            if (!first) sb.Append(",");
            first = false;
            AppendGameObjectJson(sb, obj);
        }
        sb.Append("]");
        return sb.ToString();
    }

    private static string GetFullHierarchy()
    {
        var sb = new StringBuilder();
        sb.Append("[");
        bool first = true;
        var roots = SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (var obj in roots)
        {
            if (!first) sb.Append(",");
            first = false;
            AppendHierarchyNode(sb, obj);
        }
        sb.Append("]");
        return sb.ToString();
    }

    private static void AppendHierarchyNode(StringBuilder sb, GameObject obj)
    {
        sb.Append("{");
        sb.Append("\"name\":\"" + EscapeJson(obj.name) + "\",");
        sb.Append("\"active\":" + obj.activeSelf.ToString().ToLower() + ",");
        sb.Append("\"tag\":\"" + EscapeJson(obj.tag) + "\",");
        sb.Append("\"layer\":\"" + LayerMask.LayerToName(obj.layer) + "\",");
        sb.Append("\"position\":{\"x\":" + obj.transform.position.x + ",\"y\":" + obj.transform.position.y + ",\"z\":" + obj.transform.position.z + "},");
        var comps = obj.GetComponents<Component>();
        sb.Append("\"components\":[");
        bool firstComp = true;
        foreach (var c in comps)
        {
            if (!firstComp) sb.Append(",");
            firstComp = false;
            sb.Append("\"" + c.GetType().Name + "\"");
        }
        sb.Append("],");
        sb.Append("\"children\":[");
        bool firstChild = true;
        for (int i = 0; i < obj.transform.childCount; i++)
        {
            if (!firstChild) sb.Append(",");
            firstChild = false;
            AppendHierarchyNode(sb, obj.transform.GetChild(i).gameObject);
        }
        sb.Append("]}");
    }

    private static void AppendGameObjectJson(StringBuilder sb, GameObject obj)
    {
        sb.Append("{");
        sb.Append("\"name\":\"" + EscapeJson(obj.name) + "\",");
        sb.Append("\"active\":" + obj.activeSelf.ToString().ToLower() + ",");
        sb.Append("\"position\":{\"x\":" + obj.transform.position.x + ",\"y\":" + obj.transform.position.y + ",\"z\":" + obj.transform.position.z + "},");
        var comps = obj.GetComponents<Component>();
        sb.Append("\"components\":[");
        bool firstComp = true;
        foreach (var c in comps)
        {
            if (!firstComp) sb.Append(",");
            firstComp = false;
            sb.Append("\"" + c.GetType().Name + "\"");
        }
        sb.Append("]}");
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private static (bool success, string result) RunOnMainThread(Func<string> action)
    {
        var completion = new TaskCompletionSource<(bool success, string result)>();
        void Run()
        {
            EditorApplication.update -= Run;
            try { completion.TrySetResult((true, action())); }
            catch (Exception e) { completion.TrySetResult((false, e.Message)); }
        }
        EditorApplication.update += Run;
        if (completion.Task.Wait(TimeSpan.FromSeconds(10)))
            return completion.Task.Result;
        EditorApplication.update -= Run;
        return (false, "Unity main thread operation timed out.");
    }

    private static bool ShouldSkipStartup()
    {
        if (Application.isBatchMode || InternalEditorUtility.inBatchMode) return true;
        if (AssetDatabase.IsAssetImportWorkerProcess()) return true;
        return false;
    }

    private static int LoadPortFromSettings()
    {
        try
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string settingsPath = Path.Combine(projectRoot, SETTINGS_PATH);
            if (!File.Exists(settingsPath)) return DEFAULT_PORT;
            string json = File.ReadAllText(settingsPath);
            var parsed = SimpleJson.Parse(json);
            if (parsed.ContainsKey("Port") && int.TryParse(parsed["Port"], out int configuredPort))
                return configuredPort;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[UnityMCP] Failed to read settings, using default port. " + e.Message);
        }
        return DEFAULT_PORT;
    }

    private static Type GetTypeByName(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            foreach (var type in assembly.GetTypes())
            {
                if (type.Name == name) return type;
            }
        }
        return null;
    }

    private static void SetSerializedProperty(SerializedProperty prop, string value)
    {
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Float: prop.floatValue = float.Parse(value); break;
            case SerializedPropertyType.Integer: prop.intValue = int.Parse(value); break;
            case SerializedPropertyType.Boolean: prop.boolValue = value.ToLower() == "true"; break;
            case SerializedPropertyType.String: prop.stringValue = value; break;
            case SerializedPropertyType.Enum: prop.enumValueIndex = int.Parse(value); break;
            case SerializedPropertyType.Vector3:
            {
                var parts = value.Split(',');
                if (parts.Length == 3)
                    prop.vector3Value = new Vector3(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]));
                break;
            }
            case SerializedPropertyType.Vector2:
            {
                var parts = value.Split(',');
                if (parts.Length == 2)
                    prop.vector2Value = new Vector2(float.Parse(parts[0]), float.Parse(parts[1]));
                break;
            }
            case SerializedPropertyType.Color:
            {
                var parts = value.Split(',');
                if (parts.Length >= 3)
                    prop.colorValue = new Color(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]),
                        parts.Length == 4 ? float.Parse(parts[3]) : 1f);
                break;
            }
        }
    }

    private static string GetSerializedPropertyValue(SerializedProperty prop)
    {
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Float: return prop.floatValue.ToString();
            case SerializedPropertyType.Integer: return prop.intValue.ToString();
            case SerializedPropertyType.Boolean: return prop.boolValue.ToString();
            case SerializedPropertyType.String: return prop.stringValue;
            case SerializedPropertyType.Enum: return prop.enumNames[prop.enumValueIndex];
            case SerializedPropertyType.Vector3: return prop.vector3Value.ToString();
            case SerializedPropertyType.Vector2: return prop.vector2Value.ToString();
            case SerializedPropertyType.Color: return prop.colorValue.ToString();
            case SerializedPropertyType.ObjectReference:
                return prop.objectReferenceValue != null ? prop.objectReferenceValue.name : "null";
            default: return prop.propertyType.ToString();
        }
    }

    private static string EscapeJson(string s)
    {
        if (s == null) return "";
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", "\\t");
    }
}

// ─── Minimal JSON parser ──────────────────────────────────────────────────────
public static class SimpleJson
{
    public static Dictionary<string, string> Parse(string json)
    {
        var result = new Dictionary<string, string>();
        json = json.Trim().TrimStart('{').TrimEnd('}');
        foreach (var pair in SplitPairs(json))
        {
            var kv = pair.Split(new char[] { ':' }, 2);
            if (kv.Length == 2)
            {
                string key = kv[0].Trim().Trim('"');
                string val = kv[1].Trim().Trim('"');
                val = val.Replace("\\\"", "\"").Replace("\\\\", "\\");
                result[key] = val;
            }
        }
        return result;
    }

    public static Dictionary<string, string> ParseDict(string json)
    {
        return Parse(json);
    }

    private static IEnumerable<string> SplitPairs(string s)
    {
        var parts = new List<string>();
        int depth = 0;
        int start = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '{' || s[i] == '[') depth++;
            else if (s[i] == '}' || s[i] == ']') depth--;
            else if (s[i] == ',' && depth == 0)
            {
                parts.Add(s.Substring(start, i - start).Trim());
                start = i + 1;
            }
        }
        if (start < s.Length) parts.Add(s.Substring(start).Trim());
        return parts;
    }
}
