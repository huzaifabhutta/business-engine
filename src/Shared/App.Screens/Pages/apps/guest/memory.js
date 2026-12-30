// What this phone remembers. Some browsers forbid it, and then it only lasts until the page is closed.

const meanwhile = new Map();

export function kept(name) {
  try { return JSON.parse(localStorage.getItem(`guest-${name}`)) ?? meanwhile.get(name) ?? null; } catch { return meanwhile.get(name) ?? null; }
}

export function keep(name, value) {
  meanwhile.set(name, value);
  try { localStorage.setItem(`guest-${name}`, JSON.stringify(value)); } catch { /* It stays in the page. */ }
}

// Nobody else can guess it, so it shows which orders are those of this phone. It says nothing about the person.
export const secret = kept("phone") ?? create();

function create() {
  const made = Array.from(crypto.getRandomValues(new Uint8Array(32)), byte => byte.toString(16).padStart(2, "0")).join("");
  keep("phone", made);
  return made;
}
