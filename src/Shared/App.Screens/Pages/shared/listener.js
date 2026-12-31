// One connection for all tabs of a browser. A browser opens only six to the same address, so a sixth tab with its own one would stay empty.
import { follow } from "./stream.js";

const streams = new Map();

self.onconnect = ({ ports: [page] }) => {
  let leave = () => {};

  // A page says who is signed in there, and null when it goes away.
  page.onmessage = ({ data: headers }) => {
    leave();
    leave = headers ? join(page, headers) : () => {};
  };
};

function join(page, headers) {
  const key = JSON.stringify(headers);
  const stream = streams.get(key) ?? open(key, headers);
  stream.pages.add(page);

  // The others heard the beginning already. This page reads everything now and hears what comes after that.
  if (stream.isConnected) page.postMessage({ event: "start", type: null });
  return () => {
    stream.pages.delete(page);
    if (stream.pages.size === 0) close(key, stream);
  };
}

function open(key, headers) {
  const stream = { pages: new Set(), isConnected: false, stop: null };
  streams.set(key, stream);
  stream.stop = follow(headers, news => {
    if (news.event === "start") stream.isConnected = true;
    if (news.event === "lost") stream.isConnected = false;
    if (news.event === "ended") close(key, stream);
    for (const page of stream.pages) page.postMessage(news);
  });
  return stream;
}

function close(key, stream) {
  stream.stop();
  if (streams.get(key) === stream) streams.delete(key);
}
