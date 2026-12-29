// Two short tones that the browser makes itself. Each device remembers whether it wants them.

import * as api from "./api.js";

let audio = null;

export const isSoundOn = () => api.recall("sound") === true;

// Browsers stay silent until somebody touched the page.
export const isSilenced = () => isSoundOn() && audio?.state !== "running";

export async function wake() {
  if (!isSoundOn()) return;
  audio ??= new AudioContext();
  if (audio.state === "running") return;

  // Without a touch, this promise may never end.
  await Promise.race([audio.resume(), new Promise(goOn => setTimeout(goOn, 300))]);
}

export async function turnSound(isOn) {
  api.keep("sound", isOn ? true : null);
  await wake();
  ring();
}

export function ring() {
  if (!isSoundOn() || isSilenced()) return;
  tone(880, 0, .2);
  tone(1175, .2, .45);
}

function tone(pitch, after, length) {
  const [from, volume, source] = [audio.currentTime + after, audio.createGain(), audio.createOscillator()];
  source.type = "triangle";
  source.frequency.value = pitch;
  volume.gain.setValueAtTime(.8, from);
  volume.gain.exponentialRampToValueAtTime(.001, from + length);
  source.connect(volume).connect(audio.destination);
  source.start(from);
  source.stop(from + length);
}
