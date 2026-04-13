#!/usr/bin/env node

const fs = require("fs");
const http = require("http");
const path = require("path");
const readline = require("readline");

const PROJECT_ROOT = path.resolve(__dirname, "..");
const SETTINGS_PATH = path.join(PROJECT_ROOT, "ProjectSettings", "McpUnitySettings.json");
const DEFAULT_PORT = 3456;

function loadSettings() {
  try { return JSON.parse(fs.readFileSync(SETTINGS_PATH, "utf8")); }
  catch { return {}; }
}

function getUnityPort() {
  const settings = loadSettings();
  return Number.isInteger(settings.Port) ? settings.Port : DEFAULT_PORT;
}

function send(message) {
  process.stdout.write(JSON.stringify(message) + "\n");
}

function formatResult(result) {
  if (typeof result?.result === "string") return result.result;
  try { return JSON.stringify(result?.result ?? result); }
  catch { return String(result?.result ?? result); }
}

function httpRequest({ method, pathName, body }) {
  const port = getUnityPort();
  return new Promise((resolve) => {
    const payload = body ? JSON.stringify(body) : null;
    const req = http.request(
      {
        hostname: "127.0.0.1",
        port,
        path: pathName,
        method,
        headers: payload
          ? { "Content-Type": "application/json", "Content-Length": Buffer.byteLength(payload) }
          : {},
      },
      (res) => {
        let data = "";
        res.on("data", (chunk) => { data += chunk; });
        res.on("end", () => {
          try { resolve(JSON.parse(data)); }
          catch { resolve({ success: false, result: data || "Invalid JSON response from Unity" }); }
        });
      }
    );
    req.on("error", (error) => {
      resolve({ success: false, result: `Unity bridge unavailable on port ${port}: ${error.message}` });
    });
    if (payload) req.write(payload);
    req.end();
  });
}

async function callUnity(command, args = {}) {
  return httpRequest({ method: "POST", pathName: "/execute", body: { command, args } });
}

async function pingUnity() {
  return httpRequest({ method: "GET", pathName: "/ping" });
}

async function getSceneInfo() {
  return httpRequest({ method: "GET", pathName: "/scene_info" });
}

async function getHierarchy() {
  return httpRequest({ method: "GET", pathName: "/hierarchy" });
}

// ─── Tool definitions ──────────────────────────────────────────────────────────

const tools = [
  // ── Ping / Info
  {
    name: "unity_ping",
    description: "Check whether the Unity Editor bridge is reachable.",
    inputSchema: { type: "object", properties: {} },
  },
  {
    name: "unity_scene_info",
    description: "Get all root GameObjects and their components from the current scene.",
    inputSchema: { type: "object", properties: {} },
  },
  {
    name: "unity_hierarchy",
    description: "Get the full scene hierarchy including children, tags, layers and components.",
    inputSchema: { type: "object", properties: {} },
  },
  {
    name: "unity_scene_status",
    description: "Get current scene name, path, dirty state and load state.",
    inputSchema: { type: "object", properties: {} },
  },

  // ── GameObject
  {
    name: "unity_create_primitive",
    description: "Create a primitive GameObject (Cube, Sphere, Capsule, Cylinder, Plane, Quad) in the scene.",
    inputSchema: {
      type: "object",
      properties: {
        type: { type: "string", enum: ["cube", "sphere", "capsule", "cylinder", "plane", "quad"], description: "Primitive type (default: cube)." },
        name: { type: "string", description: "Name for the GameObject." },
        parent: { type: "string", description: "Parent GameObject name (optional)." },
        x: { type: "number" }, y: { type: "number" }, z: { type: "number" },
        sx: { type: "number", description: "Scale X" }, sy: { type: "number", description: "Scale Y" }, sz: { type: "number", description: "Scale Z" },
      },
    },
  },
  {
    name: "unity_create_object",
    description: "Create a new empty GameObject in the scene.",
    inputSchema: {
      type: "object",
      properties: {
        name: { type: "string", description: "Name of the new GameObject." },
        parent: { type: "string", description: "Parent GameObject name (optional)." },
      },
      required: ["name"],
    },
  },
  {
    name: "unity_delete_object",
    description: "Delete a GameObject from the scene.",
    inputSchema: {
      type: "object",
      properties: { name: { type: "string" } },
      required: ["name"],
    },
  },
  {
    name: "unity_rename",
    description: "Rename a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        newname: { type: "string" },
      },
      required: ["target", "newname"],
    },
  },
  {
    name: "unity_duplicate",
    description: "Duplicate a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        newname: { type: "string", description: "Name for the copy (optional)." },
      },
      required: ["target"],
    },
  },
  {
    name: "unity_set_active",
    description: "Enable or disable a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        active: { type: "boolean" },
      },
      required: ["target", "active"],
    },
  },
  {
    name: "unity_set_tag",
    description: "Set the tag of a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        tag: { type: "string" },
      },
      required: ["target", "tag"],
    },
  },
  {
    name: "unity_set_layer",
    description: "Set the layer of a GameObject by layer name.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        layer: { type: "string", description: "Layer name e.g. Default, UI, Player." },
      },
      required: ["target", "layer"],
    },
  },
  {
    name: "unity_set_parent",
    description: "Set the parent of a GameObject. Leave parent empty to unparent.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        parent: { type: "string", description: "Parent name, or empty string to unparent." },
      },
      required: ["target"],
    },
  },

  // ── Transform
  {
    name: "unity_set_position",
    description: "Set the world position of a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        x: { type: "number" }, y: { type: "number" }, z: { type: "number" },
      },
      required: ["target", "x", "y", "z"],
    },
  },
  {
    name: "unity_set_rotation",
    description: "Set the world rotation of a GameObject using Euler angles.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        x: { type: "number" }, y: { type: "number" }, z: { type: "number" },
      },
      required: ["target", "x", "y", "z"],
    },
  },
  {
    name: "unity_set_scale",
    description: "Set the local scale of a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        x: { type: "number" }, y: { type: "number" }, z: { type: "number" },
      },
      required: ["target", "x", "y", "z"],
    },
  },
  {
    name: "unity_get_transform",
    description: "Get position, rotation and scale of a GameObject.",
    inputSchema: {
      type: "object",
      properties: { target: { type: "string" } },
      required: ["target"],
    },
  },

  // ── Components
  {
    name: "unity_add_component",
    description: "Add a component to a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        component: { type: "string", description: "Component type name e.g. Rigidbody." },
      },
      required: ["target", "component"],
    },
  },
  {
    name: "unity_remove_component",
    description: "Remove a component from a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        component: { type: "string" },
      },
      required: ["target", "component"],
    },
  },
  {
    name: "unity_get_components",
    description: "Get all components attached to a GameObject.",
    inputSchema: {
      type: "object",
      properties: { target: { type: "string" } },
      required: ["target"],
    },
  },
  {
    name: "unity_set_field",
    description: "Set a serialized field value on a component. Supports float, int, bool, string, enum, Vector2, Vector3 (comma-separated), Color (r,g,b,a).",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        component: { type: "string" },
        field: { type: "string" },
        value: { type: "string" },
      },
      required: ["target", "component", "field", "value"],
    },
  },
  {
    name: "unity_get_field",
    description: "Get the value of a serialized field on a component.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        component: { type: "string" },
        field: { type: "string" },
      },
      required: ["target", "component", "field"],
    },
  },
  {
    name: "unity_get_all_fields",
    description: "Get all serialized field names and values of a component.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        component: { type: "string" },
      },
      required: ["target", "component"],
    },
  },

  // ── Find
  {
    name: "unity_find_by_tag",
    description: "Find all GameObjects with a given tag.",
    inputSchema: {
      type: "object",
      properties: { tag: { type: "string" } },
      required: ["tag"],
    },
  },
  {
    name: "unity_find_by_component",
    description: "Find all GameObjects that have a specific component.",
    inputSchema: {
      type: "object",
      properties: { component: { type: "string" } },
      required: ["component"],
    },
  },

  // ── Prefabs
  {
    name: "unity_instantiate_prefab",
    description: "Instantiate a prefab from the project into the current scene.",
    inputSchema: {
      type: "object",
      properties: {
        path: { type: "string", description: "Asset path e.g. Assets/_MyGame/Prefabs/Enemy.prefab" },
        name: { type: "string", description: "Override name for the instance (optional)." },
        parent: { type: "string", description: "Parent GameObject name (optional)." },
        x: { type: "number" }, y: { type: "number" }, z: { type: "number" },
      },
      required: ["path"],
    },
  },
  {
    name: "unity_create_prefab",
    description: "Save a scene GameObject as a prefab asset.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string", description: "GameObject name to save as prefab." },
        path: { type: "string", description: "Save path e.g. Assets/_MyGame/Prefabs/MyObject.prefab" },
      },
      required: ["target"],
    },
  },
  {
    name: "unity_unpack_prefab",
    description: "Unpack a prefab instance completely, making it a plain GameObject.",
    inputSchema: {
      type: "object",
      properties: { target: { type: "string" } },
      required: ["target"],
    },
  },
  {
    name: "unity_list_prefabs",
    description: "List all prefab asset paths in a folder.",
    inputSchema: {
      type: "object",
      properties: {
        folder: { type: "string", description: "Folder to search (default: Assets)." },
      },
    },
  },

  // ── Play Mode
  {
    name: "unity_play_mode",
    description: "Control Unity Editor play mode. Actions: enter, exit, pause, resume, toggle, step, status.",
    inputSchema: {
      type: "object",
      properties: {
        action: {
          type: "string",
          enum: ["enter", "exit", "pause", "resume", "toggle", "step", "status"],
        },
      },
      required: ["action"],
    },
  },

  // ── Scene
  {
    name: "unity_save_scene",
    description: "Save the current scene to disk.",
    inputSchema: { type: "object", properties: {} },
  },
  {
    name: "unity_load_scene",
    description: "Open a scene by asset path or scene name.",
    inputSchema: {
      type: "object",
      properties: {
        path: { type: "string", description: "Full asset path e.g. Assets/_MyGame/Scenes/Map_Hosp1.unity" },
        name: { type: "string", description: "Scene name (searches project if path not given)." },
      },
    },
  },
  {
    name: "unity_new_scene",
    description: "Create a new empty scene in the editor.",
    inputSchema: { type: "object", properties: {} },
  },

  // ── Scripts
  {
    name: "unity_read_script",
    description: "Read the contents of a C# script file.",
    inputSchema: {
      type: "object",
      properties: {
        path: { type: "string", description: "Asset path e.g. Assets/_MyGame/Scripts/PlayerController.cs" },
      },
      required: ["path"],
    },
  },
  {
    name: "unity_write_script",
    description: "Write or overwrite a C# script file and refresh the AssetDatabase.",
    inputSchema: {
      type: "object",
      properties: {
        path: { type: "string", description: "Asset path e.g. Assets/_MyGame/Scripts/MyScript.cs" },
        content: { type: "string", description: "Full C# source code." },
      },
      required: ["path", "content"],
    },
  },
  {
    name: "unity_list_scripts",
    description: "List all MonoScript (.cs) asset paths in a folder.",
    inputSchema: {
      type: "object",
      properties: {
        folder: { type: "string", description: "Folder to search (default: Assets)." },
      },
    },
  },

  // ── Assets
  {
    name: "unity_list_assets",
    description: "List assets in a project folder, optionally filtered by type.",
    inputSchema: {
      type: "object",
      properties: {
        folder: { type: "string", description: "Folder to search (default: Assets)." },
        filter: { type: "string", description: "AssetDatabase filter string e.g. t:Texture2D t:AudioClip." },
      },
    },
  },
  {
    name: "unity_refresh_assets",
    description: "Refresh the AssetDatabase (equivalent to right-click > Refresh in Project window).",
    inputSchema: { type: "object", properties: {} },
  },
  {
    name: "unity_delete_asset",
    description: "Delete an asset from the project.",
    inputSchema: {
      type: "object",
      properties: {
        path: { type: "string", description: "Asset path to delete." },
      },
      required: ["path"],
    },
  },

  // ── Undo / Redo
  {
    name: "unity_undo",
    description: "Perform undo in the Unity Editor.",
    inputSchema: {
      type: "object",
      properties: {
        steps: { type: "number", description: "Number of undo steps (default 1)." },
      },
    },
  },
  {
    name: "unity_redo",
    description: "Perform redo in the Unity Editor.",
    inputSchema: {
      type: "object",
      properties: {
        steps: { type: "number", description: "Number of redo steps (default 1)." },
      },
    },
  },

  // ── Editor Utility
  {
    name: "unity_focus_object",
    description: "Select and frame a GameObject in the Scene view.",
    inputSchema: {
      type: "object",
      properties: { target: { type: "string" } },
      required: ["target"],
    },
  },
  {
    name: "unity_select_object",
    description: "Select a GameObject in the Hierarchy.",
    inputSchema: {
      type: "object",
      properties: { target: { type: "string" } },
      required: ["target"],
    },
  },
  {
    name: "unity_log",
    description: "Print a message to the Unity Console.",
    inputSchema: {
      type: "object",
      properties: {
        message: { type: "string" },
        level: { type: "string", enum: ["info", "warn", "error"], description: "Log level (default: info)." },
      },
      required: ["message"],
    },
  },
];

// ─── Tool handler ──────────────────────────────────────────────────────────────

function buildToolResult(result) {
  return {
    content: [
      {
        type: "text",
        text: result.success ? `OK: ${formatResult(result)}` : `ERROR: ${formatResult(result)}`,
      },
    ],
    isError: !result.success,
  };
}

async function handleToolCall(name, input) {
  if (name === "unity_ping") return pingUnity();
  if (name === "unity_scene_info") return getSceneInfo();
  if (name === "unity_hierarchy") return getHierarchy();

  const command = name.replace(/^unity_/, "");
  const args = {};
  for (const [key, value] of Object.entries(input || {})) {
    args[key] = String(value);
  }
  return callUnity(command, args);
}

// ─── MCP stdio loop ────────────────────────────────────────────────────────────

const rl = readline.createInterface({ input: process.stdin, crlfDelay: Infinity });

rl.on("line", async (line) => {
  let message;
  try { message = JSON.parse(line); }
  catch { return; }

  if (message.method === "initialize") {
    send({
      jsonrpc: "2.0",
      id: message.id,
      result: {
        protocolVersion: "2024-11-05",
        capabilities: { tools: {} },
        serverInfo: { name: "unity-mcp", version: "2.0.0" },
      },
    });
    return;
  }

  if (message.method === "notifications/initialized") return;

  if (message.method === "tools/list") {
    send({ jsonrpc: "2.0", id: message.id, result: { tools } });
    return;
  }

  if (message.method === "tools/call") {
    const toolName = message.params?.name;
    const input = message.params?.arguments ?? {};
    const toolExists = tools.some((t) => t.name === toolName);

    if (!toolExists) {
      send({
        jsonrpc: "2.0",
        id: message.id,
        error: { code: -32602, message: `Unknown tool: ${toolName}` },
      });
      return;
    }

    const result = await handleToolCall(toolName, input);
    send({ jsonrpc: "2.0", id: message.id, result: buildToolResult(result) });
    return;
  }

  send({
    jsonrpc: "2.0",
    id: message.id,
    error: { code: -32601, message: `Method not found: ${message.method}` },
  });
});
