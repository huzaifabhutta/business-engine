// What guests of a restaurant read instead of the words for every kind of business.

import { isForDrinks } from "./wishes.js";

// A guest presses these instead of typing them.
export const wishesFor = category => isForDrinks(category) ? ["wish.less-sugar", "wish.no-ice"] : ["wish.less-spicy", "wish.no-chilli"];

export const words = {
  "catalog": ["Menu", "مینو"],
  "find": ["Search the menu", "مینو میں تلاش کریں"],
  "note": ["Note for the kitchen", "کچن کے لیے نوٹ"],
  "note-example": ["Example: no onions", "مثال: پیاز کے بغیر"],
  "wish.less-spicy": ["Less spicy", "کم مرچ"],
  "wish.no-chilli": ["No green chilli", "ہری مرچ کے بغیر"],
  "wish.less-sugar": ["Less sugar", "کم چینی"],
  "wish.no-ice": ["No ice", "برف کے بغیر"],
  "waiting-explain": ["Staff confirm the first order. Later orders go directly to the kitchen.", "پہلے آرڈر کی تصدیق عملہ کرتا ہے۔ بعد کے آرڈر براہ راست کچن جاتے ہیں۔"],
  "nobody": ["The order was not confirmed in time. Ask a waiter.", "آرڈر کی بروقت تصدیق نہیں ہوئی۔ ویٹر سے رجوع کریں۔"],
  "status.HandedOver": ["Served", "پیش کر دیا گیا"],
  "whole-table": ["All orders from this table are on one bill.", "اس میز کے تمام آرڈر ایک ہی بل پر ہیں۔"],
  "call.staff": ["Call waiter", "ویٹر کو بلائیں"],
  "refused:choice.not-offered": ["An item is no longer on the menu. Review your order.", "ایک آئٹم اب مینو میں نہیں۔ اپنے آرڈر کا جائزہ لیں۔"],
};
