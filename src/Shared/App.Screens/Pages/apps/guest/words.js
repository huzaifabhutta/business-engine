// Every word that guests see, in English and Urdu. Names of items come from the business.

import { NoConnection } from "./api.js";
import { keep, kept } from "./memory.js";

const words = {
  "other-language": ["اردو", "English"],
  "loading": ["Loading…", "لوڈ ہو رہا ہے…"],
  "scan": ["Scan the QR code to order.", "آرڈر کے لیے کیو آر کوڈ اسکین کریں۔"],
  "again": ["Try again", "دوبارہ کوشش کریں"],
  "close": ["Close", "بند کریں"],

  "catalog": ["Items", "آئٹمز"],
  "find": ["Search items", "آئٹم تلاش کریں"],
  "nothing-found": ["No results.", "کوئی نتیجہ نہیں۔"],
  "other": ["More", "مزید"],
  "sold-out": ["Unavailable", "دستیاب نہیں"],
  "size": ["Size", "سائز"],
  "extras": ["Options", "اضافی انتخاب"],
  "quantity": ["Quantity", "تعداد"],
  "note": ["Note", "نوٹ"],
  "note-example": ["Example: packed separately", "مثال: الگ پیک کریں"],
  "less": ["One less", "ایک کم"],
  "more": ["One more", "ایک زیادہ"],
  "add": ["Add to order", "آرڈر میں شامل کریں"],
  "added": ["{item} was added. The order has not been sent yet.", "{item} شامل ہو گیا۔ آرڈر ابھی نہیں بھیجا گیا۔"],

  "review": ["View order", "آرڈر دیکھیں"],
  "piece": ["1 item", "1 آئٹم"],
  "pieces": ["{count} items", "{count} آئٹمز"],
  "your-order": ["Your order", "آپ کا آرڈر"],
  "send": ["Send order", "آرڈر بھیجیں"],
  "sent-first": ["Order sent. A member of staff will confirm it.", "آرڈر بھیج دیا گیا۔ عملہ اس کی تصدیق کرے گا۔"],
  "sent": ["Order sent.", "آرڈر بھیج دیا گیا۔"],
  "still-sending": ["No connection. The order will be sent automatically.", "رابطہ منقطع ہے۔ آرڈر خود بخود بھیج دیا جائے گا۔"],
  "sending": ["Sending order…", "آرڈر بھیجا جا رہا ہے…"],
  "empty": ["The order is empty.", "آرڈر خالی ہے۔"],
  "remove-short": ["Remove", "ہٹائیں"],
  "remove": ["Remove {item}", "{item} ہٹائیں"],
  "gone": ["No longer available. Remove it to continue.", "اب دستیاب نہیں۔ جاری رکھنے کے لیے اسے ہٹائیں۔"],
  "new-price": ["New price", "نئی قیمت"],
  "subtotal": ["Subtotal", "ذیلی کل"],
  "total-cash": ["Total by cash", "نقد ادائیگی پر کل"],
  "total-digital": ["Total by card or digital", "کارڈ یا ڈیجیٹل ادائیگی پر کل"],
  "tax-in": ["Tax included: {amount}", "ٹیکس شامل: {amount}"],
  "pay-staff": ["Payment is made to the staff, not on this page.", "ادائیگی عملے کو کی جاتی ہے، اس صفحے پر نہیں۔"],
  "tax": ["Tax may be added to the bill. Payment is made to the staff, not on this page.", "بل میں ٹیکس شامل ہو سکتا ہے۔ ادائیگی عملے کو کی جاتی ہے، اس صفحے پر نہیں۔"],

  "table": ["Orders and service", "آرڈر اور سروس"],
  "add-more": ["Add more items", "مزید آئٹم شامل کریں"],
  "no-orders": ["No orders yet.", "ابھی کوئی آرڈر نہیں۔"],
  "waiting": ["Waiting for confirmation", "تصدیق کا انتظار"],
  "waiting-explain": ["Staff confirm the first order. Later orders are placed directly.", "پہلے آرڈر کی تصدیق عملہ کرتا ہے۔ بعد کے آرڈر براہ راست درج ہوتے ہیں۔"],
  "take-back": ["Withdraw order", "آرڈر واپس لیں"],
  "taken-back": ["Order withdrawn.", "آرڈر واپس لے لیا گیا۔"],
  "refused": ["Declined", "مسترد"],
  "nobody": ["The order was not confirmed in time. Ask the staff.", "آرڈر کی بروقت تصدیق نہیں ہوئی۔ عملے سے رجوع کریں۔"],
  "accepted": ["Order confirmed.", "آرڈر کی تصدیق ہو گئی۔"],
  "status.Requested": ["Waiting for confirmation", "تصدیق کا انتظار"],
  "status.Accepted": ["In preparation", "تیاری جاری ہے"],
  "status.Ready": ["Ready", "تیار"],
  "status.HandedOver": ["Handed over", "حوالے کر دیا گیا"],
  "status.Completed": ["Completed", "مکمل"],
  "status.Refused": ["Declined", "مسترد"],
  "status.Failed": ["Not delivered", "پہنچایا نہیں جا سکا"],
  "status.Cancelled": ["Cancelled", "منسوخ"],
  "status.paid": ["Paid. Thank you.", "ادائیگی ہو گئی۔ شکریہ۔"],
  "total": ["Total", "کل"],
  "whole-table": ["All orders from here are on one bill.", "یہاں کے تمام آرڈر ایک ہی بل پر ہیں۔"],

  "call.staff": ["Call staff", "عملے کو بلائیں"],
  "call.bill": ["Request bill", "بل طلب کریں"],
  "called": ["Requested at {time}. Staff have been notified.", "{time} پر درخواست کی گئی۔ عملے کو اطلاع مل چکی ہے۔"],
  "coming": ["A member of staff is on the way.", "عملے کا رکن آ رہا ہے۔"],

  "closed": ["Orders cannot be placed here at present. Ask the staff.", "اس وقت یہاں سے آرڈر نہیں ہو سکتا۔ عملے سے رجوع کریں۔"],
  "no-connection": ["No connection. Check your internet.", "رابطہ منقطع ہے۔ اپنا انٹرنیٹ چیک کریں۔"],
  "failed": ["The action was not completed. Try again.", "عمل مکمل نہیں ہو سکا۔ دوبارہ کوشش کریں۔"],
  "refused:selfordering.order-waiting": ["Your last order is waiting for confirmation. Order again after it is accepted.", "آپ کا پچھلا آرڈر تصدیق کے انتظار میں ہے۔ قبول ہونے کے بعد دوبارہ آرڈر کریں۔"],
  "refused:selfordering.paused": ["Ordering from here is paused. Ask the staff.", "یہاں سے آرڈر فی الحال روک دیے گئے ہیں۔ عملے سے رجوع کریں۔"],
  "refused:selfordering.code-unknown": ["This code is no longer valid. Ask the staff.", "یہ کوڈ اب کارآمد نہیں۔ عملے سے رجوع کریں۔"],
  "refused:request.too-many": ["Too many attempts. Try again in one minute.", "کوششیں حد سے زیادہ ہیں۔ ایک منٹ بعد دوبارہ کوشش کریں۔"],
  "refused:request.site-closed": ["Orders cannot be placed here at present. Ask the staff.", "اس وقت یہاں سے آرڈر نہیں ہو سکتا۔ عملے سے رجوع کریں۔"],
  "refused:call.site-closed": ["Service calls are not available at present.", "اس وقت سروس کال دستیاب نہیں۔"],
  "refused:choice.price-changed": ["A price has changed. Review your order.", "ایک قیمت تبدیل ہو گئی ہے۔ اپنے آرڈر کا جائزہ لیں۔"],
  "refused:choice.not-offered": ["An item is no longer available. Review your order.", "ایک آئٹم اب دستیاب نہیں۔ اپنے آرڈر کا جائزہ لیں۔"],
  "refused:choice.too-many": ["This order is too large. Ask the staff.", "یہ آرڈر بہت بڑا ہے۔ عملے سے رجوع کریں۔"],
  "refused:choice.note-long": ["The note is too long.", "نوٹ بہت طویل ہے۔"],
  "refused:order.sold-out": ["An item is no longer available. Review your order.", "ایک آئٹم اب دستیاب نہیں۔ اپنے آرڈر کا جائزہ لیں۔"],
};

let language = kept("language") ?? null;

/** What this kind of business says instead. */
export const adaptWords = better => { Object.assign(words, better); };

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
