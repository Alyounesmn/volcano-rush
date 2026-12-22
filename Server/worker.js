// Volcano Rush relay on Cloudflare Workers + Durable Objects (free plan, always online, no server to rent).
// One Durable Object = one room. Deploy with:  npx wrangler login   then   npx wrangler deploy
// Clients connect to  wss://<name>.<account>.workers.dev/create   or   .../room/<CODE>.
import { Room, randomCode, cleanCode, PROTOCOL } from "./room.js";

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    let code = null, create = false;
    if (url.pathname === "/create") {
      create = true;
      code = cleanCode(url.searchParams.get("code") || "") || randomCode();
    } else {
      const m = url.pathname.match(/^\/room\/([A-Za-z0-9]{4,8})$/);
      code = m ? cleanCode(m[1]) : null;
    }
    if (!code) return new Response(`Volcano Rush relay OK (protocol ${PROTOCOL})\n`);
    if (request.headers.get("Upgrade") !== "websocket") return new Response("WebSocket expected", { status: 426 });
    const stub = env.ROOMS.get(env.ROOMS.idFromName(code));
    const inner = new URL(request.url);
    inner.searchParams.set("room", code);
    inner.searchParams.set("create", create ? "1" : "0");
    return stub.fetch(new Request(inner.toString(), request));
  },
};

export class RoomDO {
  constructor(state, env) {
    this.state = state;
    this.room = null;
  }

  async fetch(request) {
    const url = new URL(request.url);
    const code = url.searchParams.get("room");
    const create = url.searchParams.get("create") === "1";
    if (!this.room || (create && this.room.isDead())) this.room = new Room(code);
    const room = this.room;
    const [client, server] = Object.values(new WebSocketPair());
    server.accept();
    const conn = {
      create, player: null,
      send: s => { try { server.send(s); } catch { /* closed */ } },
      close: (c, r) => { try { server.close(c, r); } catch { /* closed */ } },
    };
    server.addEventListener("message", ev => room.onMessage(conn, ev.data));
    server.addEventListener("close", () => room.onClose(conn));
    server.addEventListener("error", () => room.onClose(conn));
    return new Response(null, { status: 101, webSocket: client });
  }
}
