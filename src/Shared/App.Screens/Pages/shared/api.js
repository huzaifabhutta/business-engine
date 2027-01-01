// Talks to the engine. Every change has an ID, and a repeated ID never does anything twice, so sending again is always safe.
import { follow } from "./stream.js";

export class Refused extends Error {
  constructor({ code, message, ...details }) { super(message); this.code = code; this.details = details; }
}

export class NoConnection extends Error {}

/** The main computer cannot read its records any more. Whoever is signed in stays so until it can again. */
export const damaged = "database.damaged";

const unanswered = new Map();
let identity = read("device");
let session = read("session");
let whenSignedOut = () => {};
let whenChanged = () => {};

function read(name) {
  try { return JSON.parse(localStorage.getItem(name)); } catch { return null; }
}

export const keep = (name, value) => value === null ? localStorage.removeItem(name) : localStorage.setItem(name, JSON.stringify(value));
export const recall = read;

const hex = bytes => Array.from(bytes, b => b.toString(16).padStart(2, "0")).join("");

// Time first, so that new records stay together in the database. The browser's own function does not work without encryption.
export function newId() {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  const time = Date.now().toString(16).padStart(12, "0");
  bytes[6] = (bytes[6] & 0x0f) | 0x70;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const text = time + hex(bytes).slice(12);
  return [text.slice(0, 8), text.slice(8, 12), text.slice(12, 16), text.slice(16, 20), text.slice(20)].join("-");
}

let online = null;
let place = null;

/** False for an owner who came in over the internet. That browser is no device of the site. */
export const onSite = () => Boolean(identity?.deviceId);
export const device = () => identity;
export const person = () => session;
export const onSignedOut = run => { whenSignedOut = run; };

/** For pages without "listen": runs after each change that this browser made itself. */
export const onChanged = run => { whenChanged = run; };

/** Where guests order, or null. An owner who came in over the internet is there already. */
export const onlineAddress = () => onSite() ? online : location.origin;

/** Whether the sales here are only tests, or null as long as nobody asked the site. */
export const database = () => place;

/** The address of the test database, or from there that of the real one. Null if no other one is open. */
export function otherDatabase() {
  if (!place?.otherDatabase) return null;
  const other = new URL(location.pathname, location.href);
  other.port = String(Number(location.port) + place.otherDatabase);

  // A browser keeps nothing together for two ports, so this device says there who it is.
  if (!place.isTest && identity) other.hash = `#/connect/${identity.deviceId}/${identity.key}`;
  return other.href;
}

/** The sandbox was turned off, so this device goes back to real sales. */
function goBack() {
  const real = otherDatabase();
  if (!real) return;
  leave();
  location.replace(real);
}

export async function findSite() {
  const response = await reach("/screens/start.json", { cache: "no-store" });
  const start = await response.json();
  if (!response.ok) throw new Refused(start);
  place = start && { isTest: start.isTest, otherDatabase: start.otherDatabase };
  if (start?.isClosing) goBack();
  if (start) connect(start);
  online = start?.onlineAddress ?? null;
  if (start && (identity?.businessId !== start.businessId || identity?.siteId !== start.siteId)) {
    identity = { businessId: start.businessId, siteId: start.siteId, deviceId: newId(), key: hex(crypto.getRandomValues(new Uint8Array(32))), isKnown: false };
    keep("device", identity);
    leave();
  }
  return start;
}

/**
 * Takes over the counter that a link names. Only this computer itself can open such a link, because anyone could send one. A test database
 * beside a real one takes it from every device, because nothing there is real.
 */
function connect(start) {
  const [, page, deviceId, key] = location.hash.split("/");
  if (page !== "connect" || !key) return;
  history.replaceState(null, "", location.pathname);
  if (!(start.isTest && start.otherDatabase) && !["127.0.0.1", "localhost", "[::1]"].includes(location.hostname)) return;
  identity = { businessId: start.businessId, siteId: start.siteId, deviceId, key, isKnown: true };
  keep("device", identity);
  leave();
}

export async function introduce(name) {
  await send("RequestDevice", { name, key: identity.key });
  identity.isKnown = true;
  keep("device", identity);
}

export async function signIn(user, pin) {
  session = { userId: user.userId, name: user.name, role: user.role, code: null };
  const result = await send("SignIn", { pin });
  if (result.status === "SignedIn") {
    session.code = result.code;
    keep("session", session);
  } else {
    session = null;
  }
  return result;
}

export async function signOut() {
  try { await send("SignOut", {}); } finally { leave(); }
}

/** An owner who came in over the internet. There is no device that someone at the site approved. */
export function enter({ businessId, siteId, userId, code }, isVisitor) {
  identity = { businessId, siteId };
  session = { userId, name: "", role: "Owner", code, isVisitor };
  keep("device", identity);
  keep("session", session);
}

export function moveTo(siteId) {
  identity = { ...identity, siteId };
  keep("device", identity);
}

function leave() {
  session = null;
  keep("session", null);
}

// Who works here, as the site said last.
let staff = [];

export async function readSite(language) {
  const site = await get(`/v1/site?language=${language}`);
  ({ staff } = site);
  return site;
}

/** Whether somebody may do something, normally whoever is signed in. The engine checks it again. */
export const may = (permission, who = session) => staff.find(person => person.userId === who?.userId)?.permissions.includes(permission) ?? false;

// Long lists and long reports come in pages. A report has its rows inside, and each page repeats its columns.
export async function ask(name, query = {}) {
  let answer = await call(`/v1/queries/${name}`, query, null);
  const all = answer.result;
  const rowsOf = result => Array.isArray(result) ? result : result.rows;
  while (answer.next) {
    answer = await call(`/v1/pages/${answer.next}`, undefined, null);
    rowsOf(all).push(...rowsOf(answer.result));
  }
  return all;
}

// If the answer got lost, the same content is sent again with the same ID, also when a person presses the button again.
// An owner can answer another site than the one on the screen.
export async function send(name, command, as = session, siteId = identity?.siteId) {
  const content = `${name} ${JSON.stringify(command)}`;
  const id = unanswered.get(content) ?? newId();
  unanswered.set(content, id);
  try {
    const answer = await call(`/v1/commands/${name}`, command, id, as, siteId);
    unanswered.delete(content);
    whenChanged();
    return answer.result;
  } catch (problem) {
    if (problem instanceof Refused) unanswered.delete(content);
    throw problem;
  }
}

// Someone else approves one change on this device. The person who is signed in stays signed in.
export async function withHelpOf(userId, pin, work) {
  const helper = { userId, code: null };
  const result = (await call("/v1/commands/SignIn", { pin }, newId(), helper)).result;
  if (result.status !== "SignedIn") return result;
  helper.code = result.code;
  try {
    await work((name, command) => send(name, command, helper));
  } finally {
    await call("/v1/commands/SignOut", {}, newId(), helper).catch(() => {});
  }
  return result;
}

async function get(path) {
  return (await call(path, undefined, null)).result;
}

async function call(path, body, commandId, as = session, siteId = identity?.siteId) {
  const response = await reach(path, {
    method: body === undefined ? "GET" : "POST",
    headers: headers(commandId, body !== undefined, as, siteId),
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const answer = await response.json();
  if (response.ok) return answer;
  if ((answer.code === "staff.signed-out" || answer.code === "staff.unknown") && as === session && session?.code) {
    leave();
    whenSignedOut();
  }
  throw new Refused(answer);
}

function headers(commandId, hasBody, as = session, siteId = identity?.siteId) {
  const all = {};
  const known = { "X-Business-Id": identity?.businessId, "X-Site-Id": siteId, "X-Device-Id": identity?.deviceId, "X-Device-Key": identity?.key };
  for (const [name, value] of Object.entries(known)) if (value) all[name] = value;
  if (hasBody) all["Content-Type"] = "application/json";
  if (commandId) all["X-Command-Id"] = commandId;
  if (as) all["X-User-Id"] = as.userId;
  if (as?.code) all["X-Sign-In-Code"] = as.code;
  return all;
}

async function reach(path, options) {
  // A large file takes longer to send with a weak signal. This allows for 20 KB in a second.
  const patience = 10000 + (options?.body?.length ?? 0) / 20;
  for (let attempt = 0; ; attempt++) {
    try {
      return await fetch(path, { ...options, signal: AbortSignal.timeout(patience) });
    } catch {
      if (attempt === 2) throw new NoConnection();
      await new Promise(go => setTimeout(go, 400 * 2 ** attempt));
    }
  }
}

// Calls "changed" with the types of what happened, and "connected" with true or false. It goes on until it is stopped.
export function listen(changed, connected) {
  return hear(headers(null, false), ({ event, type, code }) => {
    if (event === "lost") connected(false);
    if (event === "closing") goBack();
    if (event === "ended") { if (code !== damaged) leave(); whenSignedOut(); }
    // Whatever was missed while there was no connection is read again.
    if (event === "start") { connected(true); changed(null); }
    if (event === "change") changed(type);
  });
}

/** All tabs of a browser hear it over one connection. A browser that cannot do this has one for each tab that somebody looks at. */
function hear(as, tell) {
  if (!window.SharedWorker) return hearAlone(as, tell);
  const worker = new SharedWorker("/screens/shared/listener.js", { type: "module", name: "changes" });
  let stop = () => {
    clearTimeout(silence);
    worker.onerror = null;
    window.removeEventListener("pagehide", away);
    window.removeEventListener("pageshow", back);
    away();
    worker.port.close();
  };
  const away = () => worker.port.postMessage(null);
  const back = ({ persisted }) => { if (persisted) worker.port.postMessage(as); };
  window.addEventListener("pagehide", away);
  window.addEventListener("pageshow", back);
  const goAlone = () => { stop(); stop = hearAlone(as, tell); };

  // It says soon whether there is a connection. If its own file got lost on the way, it never says anything, and no error comes either.
  const silence = setTimeout(goAlone, 9000);
  worker.port.onmessage = ({ data }) => { clearTimeout(silence); tell(data); };
  worker.onerror = goAlone;
  worker.port.postMessage(as);
  return () => stop();
}

function hearAlone(as, tell) {
  let stop = null;
  const look = () => {
    if (document.visibilityState === "hidden") { stop?.(); stop = null; } else stop ??= follow(as, tell);
  };
  document.addEventListener("visibilitychange", look);
  look();
  return () => { document.removeEventListener("visibilitychange", look); stop?.(); stop = null; };
}
