// Volcano Rush relay for Node.js (LAN games, tests, or any free Node host).
//   npm install          (once, installs the "ws" package)
//   node server-node.js  (listens on port 8787, or the PORT environment variable)
// Clients connect to  ws://<this-pc>:8787/create  (new room)  or  ws://<this-pc>:8787/room/<CODE>.
import http from "node:http";
import { WebSocketServer } from "ws";
import { Room, randomCode, cleanCode, PROTOCOL } from "./room.js";

const PORT = Number(process.env.PORT || 8787);
const rooms = new Map();   // code -> Room

const httpServer = http.createServer((req, res) => {
  res.writeHead(200, { "content-type": "text/plain" });
  res.end(`Volcano Rush relay OK (protocol ${PROTOCOL}, ${rooms.size} rooms)\n`);
});

const wss = new WebSocketServer({ noServer: true, maxPayload: 64 * 1024 });

httpServer.on("upgrade", (req, socket, head) => {
  const url = new URL(req.url, "http://x");
  let code = null, create = false;
  if (url.pathname === "/create") {
    create = true;
    code = cleanCode(url.searchParams.get("code") || "");   // a wanted code (tests); refused by the room if used
    if (!code) {
      do { code = randomCode(); } while (rooms.has(code) && !rooms.get(code).isDead());
    }
  } else {
    const m = url.pathname.match(/^\/room\/([A-Za-z0-9]{4,8})$/);
    code = m ? cleanCode(m[1]) : null;
  }
  if (!code) { socket.destroy(); return; }
  wss.handleUpgrade(req, socket, head, ws => {
    let room = rooms.get(code);
    if (!room || (create && room.isDead())) { room = new Room(code); rooms.set(code, room); }
    const conn = {
      create, player: null,
      send: s => { if (ws.readyState === 1) ws.send(s); },
      close: (c, r) => { try { ws.close(c, r); } catch { /* already closed */ } },
    };
    ws.on("message", (data, isBinary) => room.onMessage(conn, isBinary ? data : data.toString()));
    ws.on("close", () => room.onClose(conn));
    ws.on("error", () => room.onClose(conn));
  });
});

// Forget rooms where nobody is connected for 30 minutes.
setInterval(() => {
  const limit = Date.now() - 30 * 60 * 1000;
  for (const [code, room] of rooms) {
    room.dropSilentPlayers();
    if (room.isDead() && room.lastActivity < limit) rooms.delete(code);
  }
}, 10000);

httpServer.listen(PORT, () => console.log(`Volcano Rush relay listening on port ${PORT}`));
