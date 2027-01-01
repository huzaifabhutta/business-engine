// Hears from the engine what changed. One connection does this for as long as somebody listens.

// The engine says something at least every 15 seconds, so a longer silence means that the network is gone.
const Silence = 40000;

// The first answer comes at once. Without this limit, a request that got lost on the way would be waited for without end, and nobody would know.
const FirstAnswer = 6000;
const Pause = 1500;
const LongestPause = 30000;

/**
 * Calls "tell" with each event of the engine, with { event: "lost" } if there is no connection, and with { event: "ended", code } if the engine
 * does not want this person any more. It goes on until then, or until it is stopped.
 */
export function follow(headers, tell) {
  const stop = new AbortController();
  run();
  return () => stop.abort();

  async function run() {
    for (let refusals = 0; !stop.signal.aborted;) {
      const attempt = new AbortController();
      const end = () => attempt.abort();
      stop.signal.addEventListener("abort", end);
      try {
        const response = await soon(fetch("/v1/changes", { headers: { ...headers, Accept: "text/event-stream" }, signal: attempt.signal }), FirstAnswer);
        if (response.ok) {
          refusals = 0;
          if (await readAll(response.body.getReader())) return;
        } else {
          const { code } = await response.json();
          if (code === "staff.signed-out" || code === "database.damaged") { say({ event: "ended", code }); return; }
          refusals++;
        }
      } catch { /* The connection ended. The line below says so. */ } finally {
        stop.signal.removeEventListener("abort", end);
        end();
      }
      say({ event: "lost" });

      // Whoever is refused again and again asks less and less often. Without a connection, it tries again soon.
      await new Promise(go => setTimeout(go, Math.min(Pause * 2 ** Math.max(refusals - 1, 0), LongestPause)));
    }
  }

  function say(news) {
    if (!stop.signal.aborted) tell(news);
  }

  /** Returns true if the engine refused this person. */
  async function readAll(reader) {
    const decoder = new TextDecoder();
    for (let text = ""; ;) {
      const { done, value } = await soon(reader.read()).catch(problem => { reader.cancel().catch(() => {}); throw problem; });
      if (done) return false;
      text += decoder.decode(value, { stream: true });
      const parts = text.split("\n\n");
      text = parts.pop();
      for (const part of parts) {
        const event = /^event: (.*)$/m.exec(part)?.[1];
        if (event === "refused") { say({ event: "ended", code: "staff.signed-out" }); return true; }
        if (event) say({ event, type: event === "change" ? JSON.parse(/^data: (.*)$/m.exec(part)[1]).type : null });
      }
    }
  }
}

function soon(work, patience = Silence) {
  let timer;
  return Promise.race([work, new Promise((_, fail) => { timer = setTimeout(() => fail(new Error("silent")), patience); })]).finally(() => clearTimeout(timer));
}
