// Every word on the screens, in English and Urdu. {Item}, {Operator} and so on become the words of the kind of business.

import { NoConnection } from "./api.js";

const words = {
  // Starting
  "connect.title": ["Connect this device", "اس ڈیوائس کو جوڑیں"],
  "connect.explain": ["Give it a name, so that a manager recognises it.", "اسے نام دیں تاکہ مینیجر پہچان سکے۔"],
  "connect.name": ["Name of this device", "ڈیوائس کا نام"],
  "connect.example": ["Tablet 1", "ٹیبلٹ 1"],
  "connect.ask": ["Ask for approval", "منظوری مانگیں"],
  "connect.waiting": ["Waiting for approval", "منظوری کا انتظار"],
  "connect.waiting-explain": ["A manager can approve it under Settings. Compare this code:", "مینیجر اسے ترتیبات میں منظور کر سکتا ہے۔ یہ کوڈ ملائیں:"],
  "connect.blocked": ["This device was blocked. Please speak to a manager.", "یہ ڈیوائس بند کر دی گئی ہے۔ مینیجر سے بات کریں۔"],
  "connect.no-site": ["This {site} is not set up yet.", "یہ {site} ابھی تیار نہیں ہے۔"],
  "sign-in.who": ["Who are you?", "آپ کون ہیں؟"],
  "sign-in.pin": ["PIN", "پن"],
  "sign-in.go": ["Sign in", "داخل ہوں"],
  "sign-in.back": ["Someone else", "کوئی اور"],
  "sign-in.wrong": ["This PIN is not right.", "یہ پن درست نہیں۔"],
  "sign-in.locked": ["Too many wrong PINs. Try again at {time}.", "بہت زیادہ غلط پن۔ {time} پر دوبارہ کوشش کریں۔"],
  "sign-out": ["Sign out", "باہر نکلیں"],
  "role.Operator": ["{Operator}", "{Operator}"],
  "role.Manager": ["Manager", "مینیجر"],
  "role.Owner": ["Owner", "مالک"],
  "language": ["اردو", "English"],

  // Everywhere
  "save": ["Save", "محفوظ کریں"],
  "saved": ["Saved", "محفوظ ہو گیا"],
  "cancel": ["Cancel", "رہنے دیں"],
  "back": ["Back", "واپس"],
  "add": ["Add", "شامل کریں"],
  "change": ["Change", "تبدیل کریں"],
  "remove": ["Remove", "ہٹائیں"],
  "name": ["Name", "نام"],
  "price": ["Price", "قیمت"],
  "position": ["Position", "ترتیب"],
  "hidden": ["Hidden", "چھپا ہوا"],
  "is-shown": ["Shown and sold", "دکھائیں اور بیچیں"],
  "no-connection": ["No connection. Nothing is lost. Please press the button again.", "رابطہ نہیں ہے۔ کچھ ضائع نہیں ہوا۔ بٹن دوبارہ دبائیں۔"],
  "offline": ["No connection. Trying again…", "رابطہ نہیں ہے۔ دوبارہ کوشش ہو رہی ہے…"],
  "failed": ["Something went wrong. Please try again.", "کچھ غلط ہو گیا۔ دوبارہ کوشش کریں۔"],

  // Devices and staff
  "devices": ["Devices", "ڈیوائسز"],
  "devices.approve": ["Approve", "منظور کریں"],
  "devices.block": ["Block", "بند کریں"],
  "devices.reason": ["Why?", "وجہ؟"],
  "devices.station": ["Code for taking payments", "ادائیگی لینے کا کوڈ"],
  "devices.station-hint": ["Leave it empty if this device only takes orders. Else, for example, 2.", "اگر صرف آرڈر لینے ہیں تو خالی چھوڑیں۔ ورنہ مثلاً 2۔"],
  "devices.Waiting": ["Waiting for approval", "منظوری کا انتظار"],
  "devices.Approved": ["Approved", "منظور شدہ"],
  "devices.Blocked": ["Blocked", "بند"],
  "devices.this": ["This device", "یہ ڈیوائس"],
  "devices.connect": ["To connect a tablet, open this address on it:", "ٹیبلٹ جوڑنے کے لیے اس پر یہ پتہ کھولیں:"],
  "devices.only-here": ["At the moment, only this computer can connect.", "ابھی صرف یہی کمپیوٹر جڑ سکتا ہے۔"],
  "staff": ["Staff", "عملہ"],
  "staff.new-pin": ["New PIN", "نیا پن"],
  "staff.pin-hint": ["4 to 8 digits", "4 سے 8 ہندسے"],
  "settings": ["Settings", "ترتیبات"],

  // Paying
  "less": ["One less", "ایک کم"],
  "more": ["One more", "ایک زیادہ"],
  "pay": ["Pay", "ادائیگی"],
  "pay.cash": ["Cash", "نقد"],
  "pay.digital": ["Card or phone", "کارڈ یا فون"],
  "pay.tax": ["with {amount} tax", "بشمول {amount} ٹیکس"],
  "pay.shares": ["Share or mix payments", "ادائیگی بانٹیں یا ملائیں"],
  "pay.not-here": ["Payments are taken at the counter.", "ادائیگی کاؤنٹر پر ہوتی ہے۔"],
  "pay.received": ["Cash received", "وصول نقد"],
  "pay.received-hint": ["Leave it empty if it is exact.", "پوری رقم ہو تو خالی چھوڑیں۔"],
  "pay.change": ["Change", "بقایا واپس"],
  "pay.take": ["Take {amount}", "{amount} وصول کریں"],
  "pay.reference": ["Reference", "حوالہ نمبر"],
  "pay.reference-hint": ["From the card slip or the app, if you have it", "کارڈ کی پرچی یا ایپ سے، اگر ہو"],
  "pay.finish": ["Finish", "مکمل کریں"],
  "pay.share": ["Share {number}", "حصہ {number}"],
  "pay.share-method": ["How share {number} is paid", "حصہ {number} کی ادائیگی کا طریقہ"],
  "pay.how-many": ["How many payments?", "کتنی ادائیگیاں؟"],
  "pay.total": ["Total", "کل"],
  "pay.mixed-hint": ["If one part is paid in cash, the tax for cash applies to the whole bill.", "اگر ایک حصہ نقد ہو تو پورے بل پر نقد والا ٹیکس لگے گا۔"],
  "pay.order-changed": ["Someone changed this order. Please look at the new total.", "کسی نے یہ آرڈر بدلا ہے۔ نیا کل دیکھیں۔"],
  "method.Cash": ["Cash", "نقد"],
  "method.Card": ["Card", "کارڈ"],
  "method.Raast": ["Raast", "راست"],
  "method.Wallet": ["Wallet app", "والٹ ایپ"],
  "method.BankTransfer": ["Bank transfer", "بینک ٹرانسفر"],
  "method.Cheque": ["Cheque", "چیک"],
  "method.CustomerCredit": ["On account", "ادھار"],

  // Receipts
  "receipt.print": ["Print", "پرنٹ کریں"],
  "receipt.done": ["Done", "مکمل"],
  "receipt.missing": ["The payment is saved. Press Print to get the receipt.", "ادائیگی محفوظ ہے۔ رسید کے لیے پرنٹ دبائیں۔"],

  // Refusals that people can meet. All others show the engine's own words.
  "refused:permission.missing": ["You may not do this. Please ask a manager.", "آپ کو اس کی اجازت نہیں۔ مینیجر سے کہیں۔"],
  "refused:order.finished": ["This order is already paid or cancelled.", "یہ آرڈر ادا یا منسوخ ہو چکا ہے۔"],
  "refused:order.address-missing": ["A delivery needs an address.", "ڈیلیوری کے لیے پتہ ضروری ہے۔"],
  "refused:order.step-impossible": ["This is not possible any more.", "اب یہ ممکن نہیں۔"],
  "refused:pin.invalid": ["A PIN has 4 to 8 digits.", "پن میں 4 سے 8 ہندسے ہوتے ہیں۔"],
  "refused:item.code-used": ["This code is already used.", "یہ کوڈ پہلے سے استعمال میں ہے۔"],
  "refused:sale.exists": ["This is already paid.", "یہ ادا ہو چکا ہے۔"],
  "refused:document.not-paid": ["The total has changed. Please take the payment again.", "کل رقم بدل گئی ہے۔ ادائیگی دوبارہ لیں۔"],
  "refused:request.too-many": ["Too many attempts. Please wait a minute.", "بہت زیادہ کوششیں۔ ایک منٹ انتظار کریں۔"],
  "refused:device.name-missing": ["Please give a name.", "نام لکھیں۔"],
  "refused:device.station-used": ["This code belongs to another device.", "یہ کوڈ دوسری ڈیوائس کا ہے۔"],
  "refused:settings.code-invalid": ["A code has 1 to 10 capital letters or digits.", "کوڈ میں 1 سے 10 بڑے حروف یا ہندسے ہوتے ہیں۔"],
};

let language = "en";
let labels = {};

export const addWords = more => Object.assign(words, more);
export const allWords = () => words;
export const currentLanguage = () => language;

export function speak(next, nextLabels) {
  language = next;
  labels = nextLabels ?? labels;
  document.documentElement.lang = next;
  document.documentElement.dir = next === "ur" ? "rtl" : "ltr";
}

export const t = (key, values) => tell(language, labels, key, values);

// In a certain language, such as that of a receipt.
export function tell(spoken, names, key, values = {}) {
  const text = words[key][spoken === "ur" ? 1 : 0];
  return text.replace(/\{([\w-]+)\}/g, (_, name) => {
    if (name in values) return values[name];
    const engineName = name[0].toUpperCase() + name.slice(1);
    const label = names[engineName] ?? fallback[engineName][spoken === "ur" ? 1 : 0];
    return name === engineName ? label : label.toLowerCase();
  });
}

// Before a device is approved, it does not know what kind of business this is.
const fallback = { Item: ["Product", "چیز"], Operator: ["Staff", "عملہ"], Site: ["Place", "جگہ"], Contact: ["Customer", "گاہک"], Station: ["Counter", "کاؤنٹر"] };

export function explain(problem) {
  if (problem instanceof NoConnection) return t("no-connection");
  if (!problem.code) { console.error(problem); return t("failed"); }
  const key = `refused:${problem.code}`;
  return key in words ? t(key) : problem.message;
}
