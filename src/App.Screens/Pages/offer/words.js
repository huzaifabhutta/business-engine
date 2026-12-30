// Every word on the page for the certificate, in English and Urdu. What stands between two | is written like this in the settings of
// the device, so it is the same in both languages.

const words = {
  "language": ["اردو", "English"],
  "title": ["Connect this device", "اس ڈیوائس کو جوڑیں"],
  "explain": [
    "This is required once per device. It encrypts the connection, so that nobody else in the Wi-Fi can read the data.",
    "یہ ہر ڈیوائس پر صرف ایک بار درکار ہے۔ اس سے رابطہ محفوظ ہو جاتا ہے، تاکہ وائی فائی میں کوئی دوسرا ڈیٹا نہ پڑھ سکے۔"],
  "kind": ["Device type", "ڈیوائس کی قسم"],
  "kind.android": ["Android", "Android"],
  "kind.apple": ["iPad, iPhone", "iPad, iPhone"],
  "kind.windows": ["Windows", "Windows"],
  "compare": [
    "Compare this code with the code on the main computer. If they differ, stop here and contact a manager.",
    "یہ کوڈ مرکزی کمپیوٹر کے کوڈ سے ملائیں۔ فرق ہو تو یہیں رکیں اور مینیجر سے رابطہ کریں۔"],
  "get": ["Download certificate", "سرٹیفکیٹ ڈاؤن لوڈ کریں"],

  "android.get": [
    "Download the certificate. If the browser shows a warning, keep the file.",
    "سرٹیفکیٹ ڈاؤن لوڈ کریں۔ براؤزر خبردار کرے تو فائل برقرار رکھیں۔"],
  "android.find": [
    "Open the device settings and search for |CA certificate|. It is often under |Security › More security settings › Encryption & credentials › Install a certificate|.",
    "ڈیوائس کی سیٹنگز کھولیں اور |CA certificate| تلاش کریں۔ یہ اکثر |Security › More security settings › Encryption & credentials › Install a certificate| میں ہوتا ہے۔"],
  "android.install": [
    "Select |CA certificate| and |Install anyway|, then select the downloaded file |main-computer.crt|.",
    "|CA certificate| اور پھر |Install anyway| منتخب کریں، اور ڈاؤن لوڈ شدہ فائل |main-computer.crt| منتخب کریں۔"],
  "android.note": [
    "Android may then warn that the network could be monitored. This warning appears for every certificate that is installed manually. This certificate works only in local networks such as this one, not for banks or other websites.",
    "اس کے بعد Android خبردار کر سکتا ہے کہ نیٹ ورک کی نگرانی ہو سکتی ہے۔ یہ انتباہ ہر دستی طور پر انسٹال کیے گئے سرٹیفکیٹ پر آتا ہے۔ یہ سرٹیفکیٹ صرف مقامی نیٹ ورک میں کارآمد ہے، بینک یا دوسری ویب سائٹس کے لیے نہیں۔"],

  "apple.get": [
    "Open this page in |Safari|. Download the certificate and select |Allow|.",
    "یہ صفحہ |Safari| میں کھولیں۔ سرٹیفکیٹ ڈاؤن لوڈ کریں اور |Allow| منتخب کریں۔"],
  "apple.install": [
    "Open |Settings|, select |Profile Downloaded|, then |Install|.",
    "|Settings| کھولیں، |Profile Downloaded| اور پھر |Install| منتخب کریں۔"],
  "apple.trust": [
    "Open |Settings › General › About › Certificate Trust Settings| and switch on |{name}|.",
    "|Settings › General › About › Certificate Trust Settings| کھولیں اور |{name}| آن کریں۔"],

  "windows.get": [
    "Download the certificate, open the file and select |Install Certificate|.",
    "سرٹیفکیٹ ڈاؤن لوڈ کریں، فائل کھولیں اور |Install Certificate| منتخب کریں۔"],
  "windows.store": [
    "Select |Current User|, then |Place all certificates in the following store|, then |Browse| and |Trusted Root Certification Authorities|.",
    "|Current User| منتخب کریں، پھر |Place all certificates in the following store|، پھر |Browse| اور |Trusted Root Certification Authorities|۔"],
  "windows.finish": [
    "Select |Next| and |Finish|, then confirm the Windows message with |Yes|.",
    "|Next| اور |Finish| منتخب کریں، پھر Windows کے پیغام کی |Yes| سے تصدیق کریں۔"],

  "return": ["Return to this page. It continues automatically.", "اس صفحے پر واپس آئیں۔ یہ خود بخود آگے بڑھ جاتا ہے۔"],
  "not-yet": ["The certificate is not installed on this device yet.", "اس ڈیوائس پر سرٹیفکیٹ ابھی انسٹال نہیں۔"],
  "stuck": [
    "If this message remains after the last step, close the browser completely and open this page again.",
    "آخری مرحلے کے بعد بھی یہ پیغام رہے تو براؤزر مکمل بند کر کے یہ صفحہ دوبارہ کھولیں۔"],
  "no-connection": [
    "The main computer does not respond. Check that this device uses the same Wi-Fi.",
    "مرکزی کمپیوٹر جواب نہیں دے رہا۔ چیک کریں کہ یہ ڈیوائس اسی وائی فائی پر ہے۔"],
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
