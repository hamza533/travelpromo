# TravelPromo connector

Lets an AI assistant on the agency's computer (Claude Desktop, Claude Code, Cursor, Codex, or any
other assistant that supports MCP servers) work with TravelPromo:

- read the agency's tours, brand kit, writing preferences and media library;
- look at photos and videos in the folders the agency shares (and only those);
- upload them into the media library (music files go to Music);
- make post drafts, written by the assistant (`create_posts_from_copy`) or by TravelPromo's AI
  (`generate_posts`), then look at the results (`wait_for_drafts`, `view_post`);
- schedule or publish, only if the agency owner allowed that for the access key.

Everything lands in the TravelPromo studio as drafts for the team to review.

## Settings

| Variable | |
|---|---|
| `TRAVELPROMO_URL` | The TravelPromo address shown in Settings → Connected tools (locally `http://localhost:5000`) |
| `TRAVELPROMO_KEY` | A personal access key from Settings → Connected tools (`tp_…`) |
| `TRAVELPROMO_KEY_FILE` | Instead of `TRAVELPROMO_KEY`: a file holding the key, so it stays out of settings files people share |
| `TRAVELPROMO_FOLDERS` | Folders the assistant may read, separated by `;` (e.g. `C:\Users\me\Pictures\Tours;D:\Footage`). Without it the assistant only uses media already in TravelPromo |
| `TRAVELPROMO_FFMPEG` | Optional path to ffmpeg, for video frames (otherwise `ffmpeg` on the PATH) |

Paths are resolved to their real location (links and `..` followed) before checking that they are
inside a shared folder.

## Setup

Settings → Connected tools shows ready-to-paste setup for each assistant with the key and folders
filled in. The shapes:

**Claude Code**

```bash
claude mcp add travelpromo --scope user -e TRAVELPROMO_URL=http://localhost:5000 -e TRAVELPROMO_KEY=tp_… -e "TRAVELPROMO_FOLDERS=C:\Users\me\Pictures\Tours" -- npx -y @travelpromo/connector
```

**Claude Desktop** (`claude_desktop_config.json`, via Settings → Developer → Edit config) and
**Cursor** (`~/.cursor/mcp.json`):

```json
{
  "mcpServers": {
    "travelpromo": {
      "command": "npx",
      "args": ["-y", "@travelpromo/connector"],
      "env": { "TRAVELPROMO_URL": "http://localhost:5000", "TRAVELPROMO_KEY": "tp_…", "TRAVELPROMO_FOLDERS": "C:\\Users\\me\\Pictures\\Tours" }
    }
  }
}
```

**Antigravity** (`~/.gemini/config/mcp_config.json`, via the agent panel → MCP Servers → Manage MCP Servers → View raw config) uses the same shape as Cursor above.

**Codex** (`~/.codex/config.toml`):

```toml
[mcp_servers.travelpromo]
command = "npx"
args = ["-y", "@travelpromo/connector"]
env = { TRAVELPROMO_URL = "http://localhost:5000", TRAVELPROMO_KEY = "tp_…", TRAVELPROMO_FOLDERS = "C:\\Users\\me\\Pictures\\Tours" }
```

**Not on npm yet.** `package.json` is marked `private` so it can't be published by accident; until
it is published, build it once and point the assistant at the built file instead of `npx`:

```bash
cd connector && npm install && npm run build
# then: "command": "node", "args": ["<repo>/connector/dist/index.js"]
```

## Development

```bash
npm install
npm run typecheck
npm test            # builds, then tests the shared-folder guard
```

Without Node on the host, run the same inside a container (Git Bash: `MSYS_NO_PATHCONV=1`):

```bash
docker run --rm --user 1000:1000 -e HOME=/tmp -v "$PWD/connector:/c" -w /c node:22-alpine sh -c "npm install && npm test"
```

To try it by hand, the MCP Inspector lists the tools and calls them:
`npx @modelcontextprotocol/inspector node dist/index.js` (with the variables above set).

Notes:

- Picture previews use `sharp` (an optional dependency with prebuilt binaries); without it, photos
  under 3.5 MB are sent as they are.
- Uploads are checked locally first (type and size, the same limits as the app: photos 20 MB,
  videos 500 MB, music 15 MB). When the agency's storage is full the upload stops; nothing is ever
  deleted to make room.
- The "From …" badge on drafts comes from the assistant's own name (Claude, Cursor, Codex…), else
  the access key's name.
- Logs go to stderr; stdout carries the protocol.
