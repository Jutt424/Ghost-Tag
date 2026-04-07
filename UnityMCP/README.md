# UnityMCP

This project uses a two-part local bridge:

- `Assets/Editor/UnityMCPServer.cs` runs inside the Unity Editor and exposes local HTTP endpoints.
- `UnityMCP/server.js` is the stdio MCP bridge that proxies MCP tool calls to the Unity Editor.

## How it works

1. Open the project in Unity.
2. Unity auto-starts the editor bridge on the port configured in `ProjectSettings/McpUnitySettings.json`.
3. Start the MCP bridge:

```bash
node UnityMCP/server.js
```

## Endpoints exposed by Unity

- `GET /ping`
- `GET /scene_info`
- `POST /execute`

## Quick test

```bash
curl -s http://127.0.0.1:8090/ping
```

If Unity is open and the bridge is running, you should get a JSON success response.
