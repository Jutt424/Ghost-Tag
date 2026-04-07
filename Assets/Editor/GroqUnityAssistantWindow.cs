using UnityEngine;
using UnityEditor;
using UnityEngine.Networking;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Reflection;

public class GroqUnityAssistantWindow : EditorWindow
{
    private string apiKey = "";
    private string userPrompt = "";
    private string responseText = "";
    private Vector2 responseScroll;
    private Vector2 logScroll;
    private List<string> executionLog = new List<string>();

    [MenuItem("Tools/Groq Unity Assistant")]
    public static void ShowWindow()
    {
        GetWindow<GroqUnityAssistantWindow>("Groq Assistant");
    }

    private void OnGUI()
    {
        GUILayout.Label("Groq Unity Assistant", EditorStyles.boldLabel);
        apiKey = EditorGUILayout.PasswordField("Groq API Key", apiKey);

        GUILayout.Space(5);

        // Selected object info
        string selected = Selection.activeGameObject != null
            ? "Selected: " + Selection.activeGameObject.name
            : "No object selected";
        EditorGUILayout.HelpBox(selected, MessageType.Info);

        GUILayout.Label("What do you want to do?");
        userPrompt = EditorGUILayout.TextArea(userPrompt, GUILayout.Height(80));

        GUI.enabled = !string.IsNullOrWhiteSpace(apiKey) && !string.IsNullOrWhiteSpace(userPrompt);
        if (GUILayout.Button("Ask & Execute", GUILayout.Height(35)))
        {
            executionLog.Clear();
            string selectedName = Selection.activeGameObject != null
                ? Selection.activeGameObject.name : "None";

            // Get scene objects list
            GameObject[] allObjects = FindObjectsOfType<GameObject>();
            StringBuilder sceneInfo = new StringBuilder();
            foreach (var obj in allObjects)
            {
                if (obj.transform.parent == null)
                    sceneInfo.AppendLine("- " + obj.name);
            }

            string finalPrompt =
                "You are a Unity Editor AI assistant. The user wants you to make changes in Unity.\n" +
                "Selected GameObject: " + selectedName + "\n" +
                "Scene root objects:\n" + sceneInfo.ToString() + "\n" +
                "User request: " + userPrompt + "\n\n" +
                "IMPORTANT: After your explanation, output EXECUTABLE COMMANDS using EXACTLY this format:\n" +
                "Each command on its own line starting with [CMD:...]\n\n" +
                "IMPORTANT: If any value has spaces, wrap it in double quotes. Example: target=\"My Object Name\"\n\n" +
                "Available commands:\n" +
                "[CMD:CREATE_OBJECT name=MyObject]\n" +
                "[CMD:CREATE_OBJECT name=MyObject parent=ParentName]\n" +
                "[CMD:DELETE_OBJECT name=MyObject]\n" +
                "[CMD:ADD_COMPONENT target=MyObject component=Rigidbody]\n" +
                "[CMD:REMOVE_COMPONENT target=MyObject component=Rigidbody]\n" +
                "[CMD:SET_FIELD target=MyObject component=PlayerController field=speed value=10]\n" +
                "[CMD:SET_POSITION target=MyObject x=0 y=1 z=0]\n" +
                "[CMD:SET_ROTATION target=MyObject x=0 y=90 z=0]\n" +
                "[CMD:SET_SCALE target=MyObject x=1 y=2 z=1]\n" +
                "[CMD:SET_ACTIVE target=MyObject active=false]\n" +
                "[CMD:RENAME target=OldName newname=NewName]\n" +
                "[CMD:SET_TAG target=MyObject tag=Player]\n" +
                "[CMD:SET_LAYER target=MyObject layer=UI]\n" +
                "[CMD:DUPLICATE target=MyObject newname=MyObjectCopy]\n" +
                "[CMD:ADD_CHILD parent=Parent child=Child]\n\n" +
                "Example response:\n" +
                "I will create an enemy and add a rigidbody to it.\n" +
                "[CMD:CREATE_OBJECT name=Enemy]\n" +
                "[CMD:ADD_COMPONENT target=Enemy component=Rigidbody]\n" +
                "[CMD:SET_POSITION target=Enemy x=5 y=0 z=5]";

            EditorCoroutineRunner.StartEditorCoroutine(SendToGroq(finalPrompt));
        }
        GUI.enabled = true;

        GUILayout.Space(8);

        // Response
        GUILayout.Label("AI Response:", EditorStyles.boldLabel);
        responseScroll = EditorGUILayout.BeginScrollView(responseScroll, GUILayout.Height(180));
        EditorGUILayout.TextArea(responseText, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();

        // Execution log
        if (executionLog.Count > 0)
        {
            GUILayout.Space(5);
            GUILayout.Label("Execution Log:", EditorStyles.boldLabel);
            logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.Height(120));
            foreach (var log in executionLog)
            {
                Color old = GUI.color;
                GUI.color = log.StartsWith("✅") ? Color.green :
                            log.StartsWith("❌") ? Color.red : Color.yellow;
                GUILayout.Label(log);
                GUI.color = old;
            }
            EditorGUILayout.EndScrollView();
        }
    }

    private IEnumerator SendToGroq(string prompt)
    {
        responseText = "Thinking...";
        Repaint();

        string url = "https://api.groq.com/openai/v1/chat/completions";

        string jsonBody =
            "{"
            + "\"model\":\"llama-3.3-70b-versatile\","
            + "\"messages\":["
            + "{\"role\":\"system\",\"content\":\"You are a Unity Editor AI assistant that outputs executable commands.\"},"
            + "{\"role\":\"user\",\"content\":" + JsonString(prompt) + "}"
            + "],"
            + "\"temperature\":0.2"
            + "}";

        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

        UnityWebRequest request = new UnityWebRequest(url, "POST");
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("Authorization", "Bearer " + apiKey);

        var operation = request.SendWebRequest();
        while (!operation.isDone)
            yield return null;

        if (request.result != UnityWebRequest.Result.Success)
        {
            responseText = "Error: " + request.error + "\n" + request.downloadHandler.text;
        }
        else
        {
            string fullResponse = ExtractContent(request.downloadHandler.text);
            responseText = fullResponse;
            ExecuteCommands(fullResponse);
        }

        request.Dispose();
        Repaint();
    }

    private void ExecuteCommands(string response)
    {
        string[] lines = response.Split('\n');
        int cmdCount = 0;

        foreach (string line in lines)
        {
            string trimmed = line.Trim();
            if (!trimmed.StartsWith("[CMD:")) continue;

            cmdCount++;
            string cmdContent = trimmed.TrimStart('[').TrimEnd(']');
            ExecuteSingleCommand(cmdContent);
        }

        if (cmdCount == 0)
            executionLog.Add("⚠ No commands found in response.");

        // Save scene
        if (cmdCount > 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            executionLog.Add("✅ Scene marked dirty — remember to save (Ctrl+S)");
        }

        Repaint();
    }

    private void ExecuteSingleCommand(string cmd)
    {
        Dictionary<string, string> args = ParseArgs(cmd);
        string cmdType = cmd.Split(' ')[0].Replace("CMD:", "");

        try
        {
            switch (cmdType)
            {
                case "CREATE_OBJECT":
                {
                    string name = args.GetValueOrDefault("name", "NewObject");
                    GameObject obj = new GameObject(name);

                    if (args.ContainsKey("parent"))
                    {
                        GameObject parent = GameObject.Find(args["parent"]);
                        if (parent != null) obj.transform.SetParent(parent.transform);
                    }

                    Undo.RegisterCreatedObjectUndo(obj, "Create " + name);
                    executionLog.Add("✅ Created: " + name);
                    break;
                }

                case "DELETE_OBJECT":
                {
                    string name = args.GetValueOrDefault("name", "");
                    GameObject obj = GameObject.Find(name);
                    if (obj != null)
                    {
                        Undo.DestroyObjectImmediate(obj);
                        executionLog.Add("✅ Deleted: " + name);
                    }
                    else executionLog.Add("❌ Not found: " + name);
                    break;
                }

                case "ADD_COMPONENT":
                {
                    string target = args.GetValueOrDefault("target", "");
                    string component = args.GetValueOrDefault("component", "");
                    GameObject obj = GameObject.Find(target);

                    if (obj != null)
                    {
                        System.Type type = GetTypeByName(component);
                        if (type != null)
                        {
                            Undo.AddComponent(obj, type);
                            executionLog.Add("✅ Added " + component + " to " + target);
                        }
                        else executionLog.Add("❌ Component type not found: " + component);
                    }
                    else executionLog.Add("❌ Object not found: " + target);
                    break;
                }

                case "REMOVE_COMPONENT":
                {
                    string target = args.GetValueOrDefault("target", "");
                    string component = args.GetValueOrDefault("component", "");
                    GameObject obj = GameObject.Find(target);

                    if (obj != null)
                    {
                        System.Type type = GetTypeByName(component);
                        if (type != null)
                        {
                            Component comp = obj.GetComponent(type);
                            if (comp != null)
                            {
                                Undo.DestroyObjectImmediate(comp);
                                executionLog.Add("✅ Removed " + component + " from " + target);
                            }
                        }
                    }
                    break;
                }

                case "SET_FIELD":
                {
                    string target = args.GetValueOrDefault("target", "");
                    string component = args.GetValueOrDefault("component", "");
                    string field = args.GetValueOrDefault("field", "");
                    string value = args.GetValueOrDefault("value", "");

                    GameObject obj = GameObject.Find(target);
                    if (obj != null)
                    {
                        System.Type type = GetTypeByName(component);
                        if (type != null)
                        {
                            Component comp = obj.GetComponent(type);
                            if (comp != null)
                            {
                                SerializedObject so = new SerializedObject(comp);
                                SerializedProperty prop = so.FindProperty(field);
                                if (prop != null)
                                {
                                    SetSerializedProperty(prop, value);
                                    so.ApplyModifiedProperties();
                                    executionLog.Add("✅ Set " + target + "." + component + "." + field + " = " + value);
                                }
                                else executionLog.Add("❌ Field not found: " + field);
                            }
                        }
                    }
                    break;
                }

                case "SET_POSITION":
                {
                    string target = args.GetValueOrDefault("target", "");
                    GameObject obj = GameObject.Find(target);
                    if (obj != null)
                    {
                        float x = float.Parse(args.GetValueOrDefault("x", "0"));
                        float y = float.Parse(args.GetValueOrDefault("y", "0"));
                        float z = float.Parse(args.GetValueOrDefault("z", "0"));
                        Undo.RecordObject(obj.transform, "Set Position");
                        obj.transform.position = new Vector3(x, y, z);
                        executionLog.Add("✅ Position set: " + target);
                    }
                    else executionLog.Add("❌ Not found: " + target);
                    break;
                }

                case "SET_ROTATION":
                {
                    string target = args.GetValueOrDefault("target", "");
                    GameObject obj = GameObject.Find(target);
                    if (obj != null)
                    {
                        float x = float.Parse(args.GetValueOrDefault("x", "0"));
                        float y = float.Parse(args.GetValueOrDefault("y", "0"));
                        float z = float.Parse(args.GetValueOrDefault("z", "0"));
                        Undo.RecordObject(obj.transform, "Set Rotation");
                        obj.transform.eulerAngles = new Vector3(x, y, z);
                        executionLog.Add("✅ Rotation set: " + target);
                    }
                    break;
                }

                case "SET_SCALE":
                {
                    string target = args.GetValueOrDefault("target", "");
                    GameObject obj = GameObject.Find(target);
                    if (obj != null)
                    {
                        float x = float.Parse(args.GetValueOrDefault("x", "1"));
                        float y = float.Parse(args.GetValueOrDefault("y", "1"));
                        float z = float.Parse(args.GetValueOrDefault("z", "1"));
                        Undo.RecordObject(obj.transform, "Set Scale");
                        obj.transform.localScale = new Vector3(x, y, z);
                        executionLog.Add("✅ Scale set: " + target);
                    }
                    break;
                }

                case "SET_ACTIVE":
                {
                    string target = args.GetValueOrDefault("target", "");
                    bool active = args.GetValueOrDefault("active", "true") == "true";
                    GameObject obj = GameObject.Find(target);
                    if (obj != null)
                    {
                        Undo.RecordObject(obj, "Set Active");
                        obj.SetActive(active);
                        executionLog.Add("✅ " + target + " active = " + active);
                    }
                    break;
                }

                case "RENAME":
                {
                    string target = args.GetValueOrDefault("target", "");
                    string newName = args.GetValueOrDefault("newname", "");
                    GameObject obj = GameObject.Find(target);
                    if (obj != null)
                    {
                        Undo.RecordObject(obj, "Rename");
                        obj.name = newName;
                        executionLog.Add("✅ Renamed " + target + " → " + newName);
                    }
                    break;
                }

                case "SET_TAG":
                {
                    string target = args.GetValueOrDefault("target", "");
                    string tag = args.GetValueOrDefault("tag", "Untagged");
                    GameObject obj = GameObject.Find(target);
                    if (obj != null)
                    {
                        Undo.RecordObject(obj, "Set Tag");
                        obj.tag = tag;
                        executionLog.Add("✅ Tag set: " + target + " = " + tag);
                    }
                    break;
                }

                case "DUPLICATE":
                {
                    string target = args.GetValueOrDefault("target", "");
                    string newName = args.GetValueOrDefault("newname", target + "_Copy");
                    GameObject obj = GameObject.Find(target);
                    if (obj != null)
                    {
                        GameObject copy = Instantiate(obj);
                        copy.name = newName;
                        Undo.RegisterCreatedObjectUndo(copy, "Duplicate " + target);
                        executionLog.Add("✅ Duplicated: " + target + " → " + newName);
                    }
                    break;
                }

                case "ADD_CHILD":
                {
                    string parent = args.GetValueOrDefault("parent", "");
                    string child = args.GetValueOrDefault("child", "");
                    GameObject parentObj = GameObject.Find(parent);
                    GameObject childObj = GameObject.Find(child);
                    if (parentObj != null && childObj != null)
                    {
                        Undo.SetTransformParent(childObj.transform, parentObj.transform, "Add Child");
                        executionLog.Add("✅ " + child + " → child of " + parent);
                    }
                    break;
                }

                default:
                    executionLog.Add("⚠ Unknown command: " + cmdType);
                    break;
            }
        }
        catch (System.Exception e)
        {
            executionLog.Add("❌ Error in " + cmdType + ": " + e.Message);
        }
    }

    private Dictionary<string, string> ParseArgs(string cmd)
    {
        var result = new Dictionary<string, string>();

        // Regex-style manual parser: handles key="value with spaces" and key=simple
        int i = 0;
        while (i < cmd.Length)
        {
            // Skip spaces
            while (i < cmd.Length && cmd[i] == ' ') i++;
            if (i >= cmd.Length) break;

            // Find '='
            int eqIdx = cmd.IndexOf('=', i);
            if (eqIdx == -1) break;

            string key = cmd.Substring(i, eqIdx - i).Trim().ToLower();
            i = eqIdx + 1;

            string val = "";
            if (i < cmd.Length && cmd[i] == '"')
            {
                // Quoted value
                i++; // skip opening quote
                int end = cmd.IndexOf('"', i);
                if (end == -1) end = cmd.Length;
                val = cmd.Substring(i, end - i);
                i = end + 1;
            }
            else
            {
                // Unquoted value — read until next space
                int end = cmd.IndexOf(' ', i);
                if (end == -1) end = cmd.Length;
                val = cmd.Substring(i, end - i);
                i = end;
            }

            if (!string.IsNullOrEmpty(key))
                result[key] = val;
        }

        return result;
    }

    private System.Type GetTypeByName(string name)
    {
        foreach (Assembly assembly in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            foreach (System.Type type in assembly.GetTypes())
            {
                if (type.Name == name)
                    return type;
            }
        }
        return null;
    }

    private void SetSerializedProperty(SerializedProperty prop, string value)
    {
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Float:
                prop.floatValue = float.Parse(value);
                break;
            case SerializedPropertyType.Integer:
                prop.intValue = int.Parse(value);
                break;
            case SerializedPropertyType.Boolean:
                prop.boolValue = value.ToLower() == "true";
                break;
            case SerializedPropertyType.String:
                prop.stringValue = value;
                break;
        }
    }

    private string JsonString(string value)
    {
        return "\"" + value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\n")
            .Replace("\r", "") + "\"";
    }

    private string ExtractContent(string json)
    {
        string key = "\"content\":\"";
        int start = json.IndexOf(key);
        if (start == -1) return json;
        start += key.Length;

        StringBuilder sb = new StringBuilder();
        bool escape = false;

        for (int i = start; i < json.Length; i++)
        {
            char c = json[i];
            if (escape)
            {
                if (c == 'n') sb.Append('\n');
                else sb.Append(c);
                escape = false;
            }
            else
            {
                if (c == '\\') escape = true;
                else if (c == '"') break;
                else sb.Append(c);
            }
        }

        return sb.ToString();
    }
}

public static class EditorCoroutineRunner
{
    private class CoroutineHolder : ScriptableObject
    {
        public IEnumerator routine;
        public void Start() { EditorApplication.update += Update; }
        private void Update()
        {
            if (routine == null || !routine.MoveNext())
            {
                EditorApplication.update -= Update;
                DestroyImmediate(this);
            }
        }
    }

    public static void StartEditorCoroutine(IEnumerator routine)
    {
        CoroutineHolder holder = ScriptableObject.CreateInstance<CoroutineHolder>();
        holder.routine = routine;
        holder.Start();
    }
}
