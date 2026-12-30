// Asks the cloud. The code stands behind the # of the address, which browsers never send with a page, so it is in no list of visited addresses.

import { secret } from "./memory.js";

const Patience = 15_000;

export class NoConnection extends Error {}

export class Refused extends Error {
  constructor(code, message) {
    super(message);
    this.code = code;
  }
}

export const code = () => location.hash.slice(1);

export async function ask(what, question = {}) {
  const stop = new AbortController();
  const patience = setTimeout(() => stop.abort(), Patience);
  let answer, content;
  try {
    answer = await fetch(`/v1/guest/${what}`, {
      method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ code: code(), phone: secret, ...question }), signal: stop.signal,
    });
    content = await answer.json();
  } catch {
    // Also a page of the Wi-Fi that wants a sign-in, or of a server in between. Neither is JSON.
    throw new NoConnection();
  } finally {
    clearTimeout(patience);
  }

  if (answer.ok) return content;
  throw new Refused(content.code, content.message);
}
