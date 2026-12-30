// What customers see of an item besides its name: a few words and a picture. The picture is made small here, before it is sent.

import * as api from "./api.js";
import { action, field, h, say } from "./dom.js";
import { explain, t } from "./words.js";

const [Width, Height] = [640, 480];

// The engine takes no larger one. As Base64, three bytes are four letters.
const MostLetters = Math.floor(80_000 / 3) * 4;

// Gives the part of a form, and what saves it once the item itself is saved.
export function presentation(itemId) {
  let before = { text: null, pictureKey: null };

  // Undefined as long as nobody chose, and null when it was removed.
  let picture;
  const text = h("textarea", { rows: 2, maxlength: 300, placeholder: t("description-example"), disabled: itemId !== null });
  const file = h("input", { type: "file", accept: "image/*", class: "file", "aria-label": t("choose-picture"), onchange: action(choose, () => say(t("picture-unreadable"), "bad")) });
  const place = h("div", { class: "picture-place" });
  const remove = h("button", { type: "button", hidden: true, onclick: () => { picture = null; draw(null); } }, t("remove-picture"));
  if (itemId) load();

  return {
    element: h("fieldset", { class: "presentation" }, h("legend", {}, t("for-guests")), field(t("description"), text),
      h("div", { class: "picture" }, place, h("div", { class: "actions" }, h("label", {}, t("choose-picture"), file), remove))),
    async save(id) {
      const words = text.value.trim() || null;
      if (!text.disabled && words !== before.text) await api.send("DescribeItem", { itemId: id, text: words });
      if (picture !== undefined && (picture !== null || before.pictureKey)) await api.send("ChangePicture", { itemId: id, jpeg: picture });
    },
  };

  async function load() {
    try {
      before = await api.ask("ReadItemDescription", { itemId });
    } catch (problem) {
      // It stays closed, so that nobody writes over what they did not see.
      return say(explain(problem), "bad");
    }

    text.value = before.text ?? "";
    text.disabled = false;
    if (picture === undefined && before.pictureKey) draw(h("img", { src: `/v1/pictures/${before.pictureKey}`, alt: "" }));
  }

  async function choose(event) {
    const chosen = event.target.files[0];
    if (!chosen) return;
    const [canvas, letters] = await shrink(chosen);
    picture = letters;
    draw(canvas);
  }

  function draw(shown) {
    place.replaceChildren(...(shown ? [shown] : []));
    remove.hidden = !shown;
    file.value = "";
  }
}

// Fills the whole picture, and cuts off what is too wide or too high.
async function shrink(file) {
  const bitmap = await createImageBitmap(file);
  const canvas = h("canvas", { width: Width, height: Height });
  const scale = Math.max(Width / bitmap.width, Height / bitmap.height);
  const [width, height] = [bitmap.width * scale, bitmap.height * scale];
  const paper = canvas.getContext("2d");
  paper.fillStyle = "#ffffff";
  paper.fillRect(0, 0, Width, Height);
  paper.imageSmoothingQuality = "high";
  paper.drawImage(bitmap, (Width - width) / 2, (Height - height) / 2, width, height);
  bitmap.close();
  for (const quality of [0.82, 0.7, 0.55, 0.4, 0.25, 0.1]) {
    const letters = canvas.toDataURL("image/jpeg", quality).split(",")[1];
    if (letters.length <= MostLetters) return [canvas, letters];
  }

  throw new Error("The picture stays too large.");
}
