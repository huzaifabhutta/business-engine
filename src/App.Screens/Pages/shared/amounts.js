// Amounts travel as text and are counted in whole paisa, because decimal numbers in a browser are not exact.

export function toPaisa(text) {
  const match = /^(-?)(\d+)(?:\.(\d{1,2})0*)?$/.exec(String(text).trim());
  if (!match) return null;
  const paisa = Number(match[2]) * 100 + Number((match[3] ?? "").padEnd(2, "0"));
  return match[1] ? -paisa : paisa;
}

export function fromPaisa(paisa) {
  const whole = Math.abs(paisa);
  return `${paisa < 0 ? "-" : ""}${Math.floor(whole / 100)}.${String(whole % 100).padStart(2, "0")}`;
}

export function toThousandths(text) {
  const match = /^(\d+)(?:\.(\d{1,3})0*)?$/.exec(String(text).trim());
  return match ? Number(match[1]) * 1000 + Number((match[2] ?? "").padEnd(3, "0")) : null;
}

export function addQuantities(one, other) {
  return count((toThousandths(one) + toThousandths(other)) / 1000);
}

export function lineTotal(line) {
  return Math.round(toPaisa(line.unitPrice) * toThousandths(line.quantity) / 1000) - toPaisa(line.discount);
}

// The first ones pay a paisa more if it cannot be divided, so together it is always exactly the total.
export function shareEqually(total, count) {
  const [each, rest] = [Math.floor(total / count), total % count];
  return Array.from({ length: count }, (_, i) => each + (i < rest ? 1 : 0));
}

export function rupees(paisa, before = "") {
  const text = fromPaisa(paisa);
  const [whole, rest] = text.split(".");
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, ",");

  // It never breaks between the currency and the number.
  const amount = `${before}Rs\u00a0${grouped}${rest === "00" ? "" : `.${rest}`}`;

  // Between Urdu words, an amount still reads from left to right.
  return document.dir === "rtl" ? `\u2066${amount}\u2069` : amount;
}

export function count(quantity) {
  return String(quantity).replace(/(\.\d*?)0+$/, "$1").replace(/\.$/, "");
}
