// The small pictures beside the dishes on the menu page. Each is only asked for when its dish can be seen.

import * as api from "../../shared/api.js";
import { h } from "../../shared/dom.js";
import { icon } from "../../shared/icons.js";

const known = new Map();
const watcher = new IntersectionObserver(seen => {
  for (const { target, isIntersecting } of seen) if (isIntersecting) {
    watcher.unobserve(target);
    load(target);
  }
}, { rootMargin: "300px" });

export const forgetPictures = () => known.clear();

export function dishPicture(itemId) {
  const place = h("span", { class: "thumbnail", "data-item": itemId }, icon("menu"));
  if (known.has(itemId)) draw(place, known.get(itemId));
  else watcher.observe(place);
  return place;
}

async function load(place) {
  const itemId = place.dataset.item;
  try {
    const { pictureKey } = await api.ask("ReadItemDescription", { itemId });
    known.set(itemId, pictureKey);
    draw(place, pictureKey);
  } catch { /* The dish can be changed without its picture. */ }
}

function draw(place, key) {
  if (key) place.replaceChildren(h("img", { src: `/v1/pictures/${key}`, alt: "", onerror: () => place.replaceChildren(icon("menu")) }));
}
