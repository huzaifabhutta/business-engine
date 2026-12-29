// Every word on the page for the certificate, in English and Urdu. What stands between two | is written like this in the settings of
// the device, so it is the same in both languages.

const words = {
  "language": ["اردو", "English"],
  "title": ["Connect this device", "اس ڈیوائس کو جوڑیں"],
  "explain": [
    "This is needed once for each device. Afterwards, nobody else in the Wi-Fi can read what it sends.",
    "یہ ہر ڈیوائس پر صرف ایک بار کرنا ہے۔ اس کے بعد وائی فائی میں کوئی دوسرا نہیں پڑھ سکتا کہ یہ کیا بھیجتی ہے۔"],
  "kind": ["Kind of device", "ڈیوائس کی قسم"],
  "kind.android": ["Android", "Android"],
  "kind.apple": ["iPad, iPhone", "iPad, iPhone"],
  "kind.windows": ["Windows", "Windows"],
  "compare": [
    "Compare this code with the one on the main computer, where its address is. If they differ, stop here.",
    "یہ کوڈ مرکزی کمپیوٹر پر پتے کے ساتھ لکھے کوڈ سے ملائیں۔ اگر فرق ہو تو یہیں رک جائیں۔"],
  "get": ["Get the certificate", "سرٹیفکیٹ لیں"],

  "android.get": [
    "Get the certificate. If the browser asks, keep the file.",
    "سرٹیفکیٹ لیں۔ اگر براؤزر پوچھے تو فائل رکھ لیں۔"],
  "android.find": [
    "Open the settings of the device, and search there for |CA certificate|. It is often under |Security › More security settings › Encryption & credentials › Install a certificate|.",
    "ڈیوائس کی سیٹنگز کھولیں اور وہاں |CA certificate| تلاش کریں۔ یہ اکثر |Security › More security settings › Encryption & credentials › Install a certificate| میں ہوتا ہے۔"],
  "android.install": [
    "Choose |CA certificate| and |Install anyway|, and then the file |main-computer.crt| among the downloads.",
    "|CA certificate| اور پھر |Install anyway| چنیں، اور ڈاؤن لوڈز میں سے فائل |main-computer.crt| کھولیں۔"],
  "android.note": [
    "Android may then say that the network could be monitored. It says so about every certificate that a person installs. This one only works inside a building, not for banks or other pages.",
    "اس کے بعد Android کہہ سکتا ہے کہ نیٹ ورک کی نگرانی ہو سکتی ہے۔ وہ ہر خود لگائے گئے سرٹیفکیٹ پر یہی کہتا ہے۔ یہ سرٹیفکیٹ صرف عمارت کے اندر کام کرتا ہے، بینک یا دوسرے صفحات کے لیے نہیں۔"],

  "apple.get": [
    "Open this page in |Safari|. Get the certificate, and press |Allow|.",
    "یہ صفحہ |Safari| میں کھولیں۔ سرٹیفکیٹ لیں اور |Allow| دبائیں۔"],
  "apple.install": [
    "Open |Settings|, press |Profile Downloaded|, and then |Install|.",
    "|Settings| کھولیں، |Profile Downloaded| دبائیں اور پھر |Install|۔"],
  "apple.trust": [
    "Open |Settings › General › About › Certificate Trust Settings|, and switch on |{name}|.",
    "|Settings › General › About › Certificate Trust Settings| کھولیں اور |{name}| آن کریں۔"],

  "windows.get": [
    "Get the certificate, open the file, and press |Install Certificate|.",
    "سرٹیفکیٹ لیں، فائل کھولیں اور |Install Certificate| دبائیں۔"],
  "windows.store": [
    "Choose |Current User|, then |Place all certificates in the following store|, and with |Browse| the store |Trusted Root Certification Authorities|.",
    "|Current User| چنیں، پھر |Place all certificates in the following store|، اور |Browse| سے |Trusted Root Certification Authorities| چنیں۔"],
  "windows.finish": [
    "Press |Next| and |Finish|, and answer the question of Windows with |Yes|.",
    "|Next| اور |Finish| دبائیں، اور Windows کے سوال کا جواب |Yes| دیں۔"],

  "return": ["Come back to this page. It goes on by itself.", "اس صفحے پر واپس آئیں۔ یہ خود آگے بڑھ جائے گا۔"],
  "not-yet": ["This device does not trust the certificate yet.", "یہ ڈیوائس ابھی سرٹیفکیٹ پر بھروسہ نہیں کرتی۔"],
  "stuck": [
    "If this stays here after the last step, close the browser completely and open this page again.",
    "اگر آخری قدم کے بعد بھی یہی لکھا رہے تو براؤزر مکمل بند کر کے یہ صفحہ دوبارہ کھولیں۔"],
  "no-connection": [
    "The main computer does not answer. Is this device in the same Wi-Fi?",
    "مرکزی کمپیوٹر جواب نہیں دے رہا۔ کیا یہ ڈیوائس اسی وائی فائی میں ہے؟"],
};

let language = navigator.language?.startsWith("ur") ? "ur" : "en";

export const allWords = () => words;
export const other = () => language === "ur" ? "en" : "ur";

export function speak(next) {
  language = next;
  document.documentElement.lang = next;
  document.documentElement.dir = next === "ur" ? "rtl" : "ltr";
}

export const spoken = () => language;

export const t = (key, values = {}) => words[key][language === "ur" ? 1 : 0].replace(/\{(\w+)\}/g, (_, name) => values[name]);
