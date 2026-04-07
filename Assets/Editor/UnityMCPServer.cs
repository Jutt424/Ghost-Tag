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
        if (ShouldSkipStartup())
        {
            return;
        }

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

        try
        {
            listener.Start();
        }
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
        try
        {
            listener?.Stop();
            listener?.Close();
        }
        catch { }

        try
        {
            if (serverThread != null && serverThread.IsAlive)
            {
                serverThread.Join(250);
            }
        }
        catch { }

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

                var operation = RunOnMainThread(() =>
                {
                    string result = ExecuteCommand(command, args);
                    EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                    return result;
                });

                bool success = operation.success;
                string result = operation.result;
                responseJson = "{\"success\":" + (success ? "true" : "false") + ",\"result\":\"" + EscapeJson(result) + "\"}";
            }
            else if (path == "/scene_info")
            {
                var operation = RunOnMainThread(GetSceneInfo);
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

            case "delete_object":
            {
                var obj = GameObject.Find(Get("name"));
                if (obj == null) return "Not found: " + Get("name");
                Undo.DestroyObjectImmediate(obj);
                return "Deleted: " + Get("name");
            }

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

            case "set_position":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj.transform, "Set Position");
                obj.transform.position = new Vector3(
                    float.Parse(Get("x", "0")),
                    float.Parse(Get("y", "0")),
                    float.Parse(Get("z", "0")));
                return "Position set for " + Get("target");
            }

            case "set_rotation":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj.transform, "Set Rotation");
                obj.transform.eulerAngles = new Vector3(
                    float.Parse(Get("x", "0")),
                    float.Parse(Get("y", "0")),
                    float.Parse(Get("z", "0")));
                return "Rotation set for " + Get("target");
            }

            case "set_scale":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj.transform, "Set Scale");
                obj.transform.localScale = new Vector3(
                    float.Parse(Get("x", "1")),
                    float.Parse(Get("y", "1")),
                    float.Parse(Get("z", "1")));
                return "Scale set for " + Get("target");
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

            case "rename":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                string newName = Get("newname");
                Undo.RecordObject(obj, "Rename");
                obj.name = newName;
                return "Renamed to " + newName;
            }

            case "duplicate":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                var copy = UnityEngine.Object.Instantiate(obj);
                copy.name = Get("newname", obj.name + "_Copy");
                Undo.RegisterCreatedObjectUndo(copy, "Duplicate");
                return "Duplicated: " + copy.name;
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

            case "set_tag":
            {
                var obj = GameObject.Find(Get("target"));
                if (obj == null) return "Not found: " + Get("target");
                Undo.RecordObject(obj, "Set Tag");
                obj.tag = Get("tag", "Untagged");
                return "Tag set: " + obj.tag;
            }

            default:
                return "Unknown command: " + command;
        }
    }

    private static (bool success, string result) RunOnMainThread(Func<string> action)
    {
        var completion = new TaskCompletionSource<(bool success, string result)>();
        void Run()
        {
            EditorApplication.update -= Run;
            try
            {
                completion.TrySetResult((true, action()));
            }
            catch (Exception e)
            {
                completion.TrySetResult((false, e.Message));
            }
        }

        EditorApplication.update += Run;

        if (completion.Task.Wait(TimeSpan.FromSeconds(5)))
        {
            return completion.Task.Result;
        }

        EditorApplication.update -= Run;

        return (false, "Unity main thread operation timed out.");
    }

    private static bool ShouldSkipStartup()
    {
        if (Application.isBatchMode || InternalEditorUtility.inBatchMode)
        {
            return true;
        }

        if (AssetDatabase.IsAssetImportWorkerProcess())
        {
            return true;
        }

        return false;
    }

    private static int LoadPortFromSettings()
    {
        try
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string settingsPath = Path.Combine(projectRoot, SETTINGS_PATH);

            if (!File.Exists(settingsPath))
            {
                return DEFAULT_PORT;
            }

            string json = File.ReadAllText(settingsPath);
            var parsed = SimpleJson.Parse(json);

            if (parsed.ContainsKey("Port") && int.TryParse(parsed["Port"], out int configuredPort))
            {
                return configuredPort;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[UnityMCP] Failed to read settings, using default port. " + e.Message);
        }

        return DEFAULT_PORT;
    }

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
        sb.Append("]");
        return sb.ToString();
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
        }
    }

    private static string EscapeJson(string s)
    {
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
    }
}

// Minimal JSON parser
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
