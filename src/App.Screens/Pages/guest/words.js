// Every word that guests see, in English and Urdu. Names of dishes come from the business.

import { NoConnection } from "./api.js";
import { keep, kept } from "./memory.js";

const words = {
  "other-language": ["اردو", "English"],
  "loading": ["One moment…", "ایک لمحہ…"],
  "scan": ["Please scan the code on your table.", "براہِ کرم اپنی میز پر لگا کوڈ سکین کریں۔"],
  "again": ["Try again", "دوبارہ کوشش کریں"],
  "close": ["Close", "بند کریں"],

  "menu": ["Menu", "مینو"],
  "find": ["Find a dish", "کھانا تلاش کریں"],
  "nothing-found": ["Nothing with this name.", "اس نام کی کوئی چیز نہیں۔"],
  "other": ["More", "مزید"],
  "from": ["from {price}", "{price} سے"],
  "sold-out": ["Sold out", "ختم ہو گیا"],
  "size": ["Size", "سائز"],
  "extras": ["Extras", "اضافی چیزیں"],
  "note": ["A wish for the kitchen", "کچن کے لیے پیغام"],
  "note-example": ["For example: less spicy", "مثلاً: مرچ کم"],
  "less": ["One less", "ایک کم"],
  "more": ["One more", "ایک زیادہ"],
  "add": ["Add", "شامل کریں"],
  "added": ["{dish} is in your order. It is not sent yet.", "{dish} آپ کے آرڈر میں ہے۔ ابھی بھیجا نہیں گیا۔"],

  "review": ["Look at your order and send it", "آرڈر دیکھیں اور بھیجیں"],
  "your-order": ["Your order", "آپ کا آرڈر"],
  "send": ["Send order", "آرڈر بھیجیں"],
  "sent-first": ["Your order was sent. A member of staff will confirm it.", "آپ کا آرڈر بھیج دیا گیا۔ عملہ اس کی تصدیق کرے گا۔"],
  "sent": ["Your order was sent.", "آپ کا آرڈر بھیج دیا گیا۔"],
  "still-sending": ["No connection. Your order is sent again by itself.", "رابطہ نہیں ہے۔ آرڈر خود بخود دوبارہ بھیجا جائے گا۔"],
  "sending": ["Sending your order…", "آرڈر بھیجا جا رہا ہے…"],
  "remove": ["Remove {dish}", "{dish} ہٹائیں"],
  "gone": ["Not available any more. Please remove it.", "اب دستیاب نہیں۔ براہِ کرم ہٹا دیں۔"],
  "new-price": ["New price", "نئی قیمت"],
  "tax": ["Tax may be added on the bill. You pay the staff, not on this page.", "بل میں ٹیکس شامل ہو سکتا ہے۔ ادائیگی عملے کو ہوگی، اس صفحے پر نہیں۔"],

  "table": ["My orders", "میرے آرڈر"],
  "no-orders": ["You have not ordered anything yet.", "آپ نے ابھی کچھ آرڈر نہیں کیا۔"],
  "waiting": ["Waiting for the staff", "عملے کا انتظار"],
  "waiting-explain": ["Your first order is confirmed by a member of staff. After that, you can add more at any time.", "پہلے آرڈر کی تصدیق عملہ کرتا ہے۔ اس کے بعد آپ کبھی بھی مزید منگوا سکتے ہیں۔"],
  "take-back": ["Take it back", "واپس لیں"],
  "taken-back": ["Your order was taken back.", "آپ کا آرڈر واپس لے لیا گیا۔"],
  "refused": ["Not accepted", "قبول نہیں ہوا"],
  "nobody": ["Nobody answered. Please call a waiter.", "کسی نے جواب نہیں دیا۔ براہِ کرم ویٹر کو بلائیں۔"],
  "accepted": ["Your order was accepted.", "آپ کا آرڈر قبول ہو گیا۔"],
  "status.Requested": ["Waiting for the staff", "عملے کا انتظار"],
  "status.Accepted": ["Being prepared", "تیار ہو رہا ہے"],
  "status.Ready": ["Ready", "تیار ہے"],
  "status.HandedOver": ["Served", "پیش کر دیا گیا"],
  "status.Completed": ["Finished", "مکمل"],
  "status.Refused": ["Not accepted", "قبول نہیں ہوا"],
  "status.Failed": ["Not delivered", "پہنچایا نہیں جا سکا"],
  "status.Cancelled": ["Cancelled", "منسوخ"],
  "status.paid": ["Paid. Thank you!", "ادائیگی ہو گئی۔ شکریہ!"],
  "total": ["Total", "کل"],
  "whole-table": ["Everybody at your table who orders here is on this bill.", "آپ کی میز سے یہاں آرڈر کرنے والے سب اسی بل پر ہیں۔"],

  "call": ["Call", "بلائیں"],
  "call.staff": ["Call a waiter", "ویٹر کو بلائیں"],
  "call.bill": ["Ask for the bill", "بل منگوائیں"],
  "called": ["Called at {time}. The staff can see it.", "{time} پر بلایا۔ عملہ دیکھ رہا ہے۔"],
  "coming": ["Somebody is coming.", "کوئی آ رہا ہے۔"],

  "closed": ["Orders are not taken here at the moment. Please ask the staff.", "اس وقت یہاں آرڈر نہیں لیے جا رہے۔ براہِ کرم عملے سے کہیں۔"],
  "no-connection": ["No connection. Please check your internet.", "رابطہ نہیں ہے۔ اپنا انٹرنیٹ دیکھیں۔"],
  "failed": ["Something went wrong. Please try again.", "کچھ غلط ہو گیا۔ دوبارہ کوشش کریں۔"],
  "refused:selfordering.code-unknown": ["This code is not in use any more. Please ask a member of staff.", "یہ کوڈ اب استعمال میں نہیں۔ براہِ کرم عملے سے پوچھیں۔"],
  "refused:request.too-many": ["That was very often. Please wait a minute.", "بہت زیادہ بار کوشش ہوئی۔ ایک منٹ انتظار کریں۔"],
  "refused:request.site-closed": ["Orders are not taken here at the moment. Please ask the staff.", "اس وقت یہاں آرڈر نہیں لیے جا رہے۔ براہِ کرم عملے سے کہیں۔"],
  "refused:call.site-closed": ["The staff cannot be called from here at the moment.", "اس وقت یہاں سے عملے کو نہیں بلایا جا سکتا۔"],
  "refused:choice.price-changed": ["A price has changed. Please look at your order again.", "ایک قیمت بدل گئی ہے۔ براہِ کرم آرڈر دوبارہ دیکھیں۔"],
  "refused:choice.not-offered": ["Something is not on the menu any more. Please look at your order again.", "ایک چیز اب مینو میں نہیں۔ براہِ کرم آرڈر دوبارہ دیکھیں۔"],
  "refused:choice.too-many": ["This is too much for one order. Please ask the staff.", "یہ ایک آرڈر کے لیے بہت زیادہ ہے۔ عملے سے کہیں۔"],
  "refused:choice.note-long": ["The wish is too long.", "پیغام بہت لمبا ہے۔"],
  "refused:order.sold-out": ["Something has just sold out. Please look at your order again.", "ایک چیز ابھی ختم ہو گئی۔ براہِ کرم آرڈر دوبارہ دیکھیں۔"],
};

let language = kept("language") ?? null;

export const allWords = () => words;
export const isChosen = () => language !== null;

export function speak(next, { isChoice = false } = {}) {
  language = next;
  if (isChoice) keep("language", next);
  document.documentElement.lang = next;
  document.documentElement.dir = next === "ur" ? "rtl" : "ltr";
}

export const spoken = () => language ?? "en";
export const other = () => spoken() === "ur" ? "en" : "ur";

export function t(key, values = {}) {
  return words[key][spoken() === "ur" ? 1 : 0].replace(/\{(\w+)\}/g, (_, name) => values[name]);
}

export function explain(problem) {
  if (problem instanceof NoConnection) return t("no-connection");
  if (!problem.code) { console.error(problem); return t("failed"); }
  const key = `refused:${problem.code}`;
  return key in words ? t(key) : t("failed");
}
