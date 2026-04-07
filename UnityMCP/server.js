#!/usr/bin/env node

const fs = require("fs");
const http = require("http");
const path = require("path");
const readline = require("readline");

const PROJECT_ROOT = path.resolve(__dirname, "..");
const SETTINGS_PATH = path.join(PROJECT_ROOT, "ProjectSettings", "McpUnitySettings.json");
const DEFAULT_PORT = 3456;

function loadSettings() {
  try {
    return JSON.parse(fs.readFileSync(SETTINGS_PATH, "utf8"));
  } catch {
    return {};
  }
}

function getUnityPort() {
  const settings = loadSettings();
  return Number.isInteger(settings.Port) ? settings.Port : DEFAULT_PORT;
}

function send(message) {
  process.stdout.write(JSON.stringify(message) + "\n");
}

function formatResult(result) {
  if (typeof result?.result === "string") {
    return result.result;
  }

  try {
    return JSON.stringify(result?.result ?? result);
  } catch {
    return String(result?.result ?? result);
  }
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
          ? {
              "Content-Type": "application/json",
              "Content-Length": Buffer.byteLength(payload),
            }
          : {},
      },
      (res) => {
        let data = "";
        res.on("data", (chunk) => {
          data += chunk;
        });
        res.on("end", () => {
          try {
            resolve(JSON.parse(data));
          } catch {
            resolve({ success: false, result: data || "Invalid JSON response from Unity" });
          }
        });
      }
    );

    req.on("error", (error) => {
      resolve({
        success: false,
        result: `Unity bridge unavailable on port ${port}: ${error.message}`,
      });
    });

    if (payload) {
      req.write(payload);
    }

    req.end();
  });
}

async function callUnity(command, args = {}) {
  return httpRequest({
    method: "POST",
    pathName: "/execute",
    body: { command, args },
  });
}

async function pingUnity() {
  return httpRequest({
    method: "GET",
    pathName: "/ping",
  });
}

async function getSceneInfo() {
  return httpRequest({
    method: "GET",
    pathName: "/scene_info",
  });
}

const tools = [
  {
    name: "unity_ping",
    description: "Check whether the Unity Editor bridge is reachable.",
    inputSchema: {
      type: "object",
      properties: {},
    },
  },
  {
    name: "unity_scene_info",
    description: "Get all root GameObjects and their components from the current scene.",
    inputSchema: {
      type: "object",
      properties: {},
    },
  },
  {
    name: "unity_create_object",
    description: "Create a new GameObject in the Unity scene.",
    inputSchema: {
      type: "object",
      properties: {
        name: { type: "string", description: "Name of the GameObject." },
        parent: { type: "string", description: "Parent object name." },
      },
      required: ["name"],
    },
  },
  {
    name: "unity_delete_object",
    description: "Delete a GameObject from the Unity scene.",
    inputSchema: {
      type: "object",
      properties: {
        name: { type: "string", description: "Name of the GameObject to delete." },
      },
      required: ["name"],
    },
  },
  {
    name: "unity_add_component",
    description: "Add a component to a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string", description: "Target GameObject name." },
        component: { type: "string", description: "Component type name, for example Rigidbody." },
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
        target: { type: "string", description: "Target GameObject name." },
        component: { type: "string", description: "Component type name." },
      },
      required: ["target", "component"],
    },
  },
  {
    name: "unity_set_field",
    description: "Set a serialized field value on a component.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string", description: "Target GameObject name." },
        component: { type: "string", description: "Component type name." },
        field: { type: "string", description: "Serialized field name." },
        value: { type: "string", description: "Field value as text." },
      },
      required: ["target", "component", "field", "value"],
    },
  },
  {
    name: "unity_set_position",
    description: "Set the world position of a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
        x: { type: "number" },
        y: { type: "number" },
        z: { type: "number" },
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
        x: { type: "number" },
        y: { type: "number" },
        z: { type: "number" },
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
        x: { type: "number" },
        y: { type: "number" },
        z: { type: "number" },
      },
      required: ["target", "x", "y", "z"],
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
        newname: { type: "string" },
      },
      required: ["target"],
    },
  },
  {
    name: "unity_get_components",
    description: "Get all components attached to a GameObject.",
    inputSchema: {
      type: "object",
      properties: {
        target: { type: "string" },
      },
      required: ["target"],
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
];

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
  if (name === "unity_ping") {
    return pingUnity();
  }

  if (name === "unity_scene_info") {
    return getSceneInfo();
  }

  const command = name.replace(/^unity_/, "");
  const args = {};

  for (const [key, value] of Object.entries(input || {})) {
    args[key] = String(value);
  }

  return callUnity(command, args);
}

const rl = readline.createInterface({
  input: process.stdin,
  crlfDelay: Infinity,
});

rl.on("line", async (line) => {
  let message;

  try {
    message = JSON.parse(line);
  } catch {
    return;
  }

  if (message.method === "initialize") {
    send({
      jsonrpc: "2.0",
      id: message.id,
      result: {
        protocolVersion: "2024-11-05",
        capabilities: { tools: {} },
        serverInfo: {
          name: "unity-mcp",
          version: "1.1.0",
        },
      },
    });
    return;
  }

  if (message.method === "notifications/initialized") {
    return;
  }

  if (message.method === "tools/list") {
    send({
      jsonrpc: "2.0",
      id: message.id,
      result: { tools },
    });
    return;
  }

  if (message.method === "tools/call") {
    const toolName = message.params?.name;
    const input = message.params?.arguments ?? {};
    const toolExists = tools.some((tool) => tool.name === toolName);

    if (!toolExists) {
      send({
        jsonrpc: "2.0",
        id: message.id,
        error: {
          code: -32602,
          message: `Unknown tool: ${toolName}`,
        },
      });
      return;
    }

    const result = await handleToolCall(toolName, input);

    send({
      jsonrpc: "2.0",
      id: message.id,
      result: buildToolResult(result),
    });
    return;
  }

  send({
    jsonrpc: "2.0",
    id: message.id,
    error: {
      code: -32601,
      message: `Method not found: ${message.method}`,
    },
  });
});
