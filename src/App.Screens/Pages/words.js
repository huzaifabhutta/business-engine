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

  "yes": ["Yes", "ہاں"],
  "no": ["No", "نہیں"],

  // Something about the main computer needs attention
  "health": ["The main computer needs attention", "مرکزی کمپیوٹر پر توجہ دیں"],
  "health.records-damaged": ["The records are damaged. Call support now.", "ریکارڈ خراب ہے۔ ابھی سپورٹ کو فون کریں۔"],
  "health.records-damaged.do": ["The check at night found damage. Do not switch the computer off and do not delete anything until support says so.", "رات کی جانچ میں خرابی ملی۔ سپورٹ کے کہنے تک کمپیوٹر بند نہ کریں اور کچھ بھی ڈیلیٹ نہ کریں۔"],
  "health.replaced": ["Another computer has replaced this one. Do not sell here.", "اس کمپیوٹر کی جگہ دوسرا کمپیوٹر لے چکا ہے۔ یہاں سیل نہ کریں۔"],
  "health.replaced.do": ["What you sell here is missing at the new computer. Open the new one, and leave this one as it is for support.", "یہاں کی سیل نئے کمپیوٹر پر نظر نہیں آئے گی۔ نیا کمپیوٹر استعمال کریں اور اسے سپورٹ کے لیے ایسے ہی رہنے دیں۔"],
  "health.low-disk-space": ["The computer is nearly full.", "کمپیوٹر میں جگہ تقریباً ختم ہے۔"],
  "health.low-disk-space.do": ["Less than 2 GB are free. Empty the recycle bin, and move photos and videos somewhere else. When nothing is free, nothing can be sold.", "2 GB سے کم جگہ باقی ہے۔ ری سائیکل بِن خالی کریں اور تصویریں اور ویڈیوز کہیں اور منتقل کریں۔ جگہ ختم ہونے پر سیل نہیں ہو سکے گی۔"],
  "health.no-backup": ["No backup for two days.", "دو دن سے بیک اپ نہیں بنا۔"],
  "health.no-backup.do": ["If the computer breaks now, the newest records may be lost. Leave it switched on. If this is still here tomorrow, call support.", "اگر کمپیوٹر ابھی خراب ہوا تو تازہ ریکارڈ ضائع ہو سکتا ہے۔ اسے چلتا رہنے دیں۔ کل بھی یہ نظر آئے تو سپورٹ کو فون کریں۔"],
  "health.not-synced": ["The online copy is more than a day old.", "آن لائن کاپی ایک دن سے زیادہ پرانی ہے۔"],
  "health.not-synced.do": ["Check the internet of the main computer. You can go on selling, and everything is sent later. If the internet works, call support.", "مرکزی کمپیوٹر کا انٹرنیٹ دیکھیں۔ سیل جاری رکھیں، سب کچھ بعد میں بھیجا جائے گا۔ انٹرنیٹ ٹھیک ہو تو سپورٹ کو فون کریں۔"],
  "health.code": ["Tell support this code: {code}", "سپورٹ کو یہ کوڈ بتائیں: {code}"],
  "backup.disk-full": ["There was not enough space for the backup.", "بیک اپ کے لیے جگہ کافی نہیں تھی۔"],

  // The records cannot be read any more
  "damage.title": ["Selling has stopped. The records on the main computer are damaged.", "سیل رک گئی ہے۔ مرکزی کمپیوٹر کا ریکارڈ خراب ہو گیا ہے۔"],
  "damage.keep": ["Do not delete anything, and do not install the program again. Leave the computer as it is.", "کچھ بھی ڈیلیٹ نہ کریں اور پروگرام دوبارہ انسٹال نہ کریں۔ کمپیوٹر کو ایسے ہی رہنے دیں۔"],
  "damage.paper": ["Write every bill on paper until this page is gone, and keep the papers.", "جب تک یہ صفحہ نظر آئے، ہر بل کاغذ پر لکھیں اور کاغذ سنبھال کر رکھیں۔"],
  "damage.call": ["Call support now, and read this out to them:", "ابھی سپورٹ کو فون کریں اور انہیں یہ پڑھ کر سنائیں:"],
  "damage.backup": ["Newest backup", "تازہ ترین بیک اپ"],
  "damage.support": ["For support", "سپورٹ کے لیے"],

  // The copy on the internet
  "copy": ["Online copy", "آن لائن کاپی"],
  "copy.good": ["up to date", "تازہ ترین"],
  "copy.look": ["please look", "براہ کرم دیکھیں"],
  "copy.explain": ["All sales are also kept safe on the internet. Without internet you can go on selling. Everything waits here and is sent later.", "تمام سیلز انٹرنیٹ پر بھی محفوظ رہتی ہیں۔ انٹرنیٹ کے بغیر بھی کام جاری رکھیں۔ سب کچھ یہاں انتظار کرتا ہے اور بعد میں بھیجا جاتا ہے۔"],
  "copy.last": ["Last sent", "آخری بار بھیجا گیا"],
  "copy.waiting": ["Still to send", "بھیجنا باقی"],
  "copy.compared": ["Last checked", "آخری بار جانچا گیا"],
  "copy.never": ["Never", "کبھی نہیں"],
  "copy.differences": ["The check found {count} differences. Please tell support.", "جانچ میں {count} فرق ملے۔ سپورٹ کو بتائیں۔"],
  "copy.problem": ["Sending does not work. Please tell support this code: {code}", "بھیجنا ممکن نہیں۔ سپورٹ کو یہ کوڈ بتائیں: {code}"],
  "copy:sync.replaced": ["Another computer has replaced this one. Do not sell here any more.", "اس کمپیوٹر کی جگہ دوسرا کمپیوٹر لے چکا ہے۔ یہاں مزید سیل نہ کریں۔"],
  "copy:sync.no-connection": ["There is no internet connection at the moment. It is tried again by itself.", "اس وقت انٹرنیٹ نہیں ہے۔ خود بخود دوبارہ کوشش ہو گی۔"],

  // Bills without a tax number
  "tax": ["Bills without a tax number", "ٹیکس نمبر کے بغیر بل"],
  "tax.short": ["Tax", "ٹیکس"],
  "tax.count": ["{count} to decide", "{count} پر فیصلہ کریں"],
  "tax.explain": ["These bills are not sent again by themselves. Look for each one at the tax authority. If it is there, enter its number. If not, send it again.", "یہ بل خود بخود دوبارہ نہیں بھیجے جاتے۔ ہر بل ٹیکس ادارے کے پاس تلاش کریں۔ اگر مل جائے تو اس کا نمبر لکھیں، ورنہ دوبارہ بھیجیں۔"],
  "tax.none": ["Nothing to decide.", "کوئی فیصلہ باقی نہیں۔"],
  "tax.not-connected": ["Bills are not sent to the tax authority from here.", "یہاں سے بل ٹیکس ادارے کو نہیں بھیجے جاتے۔"],
  "tax.waiting": ["Waiting", "انتظار میں"],
  "tax.waiting-explain": ["These are sent by themselves, one after the other.", "یہ ایک ایک کر کے خود بخود بھیجے جاتے ہیں۔"],
  "tax.none-waiting": ["Nothing is waiting.", "کچھ انتظار میں نہیں۔"],
  "tax.belongs-to": ["for", "برائے"],
  "tax.soon": ["Is sent next.", "اگلی باری پر بھیجا جائے گا۔"],
  "tax.answer": ["The tax authority says:", "ٹیکس ادارے کا جواب:"],
  "tax.enter": ["Enter number", "نمبر لکھیں"],
  "tax.enter-explain": ["Copy the number that the tax authority shows for this bill.", "وہ نمبر لکھیں جو ٹیکس ادارہ اس بل کے لیے دکھاتا ہے۔"],
  "tax.number": ["Number of the tax authority", "ٹیکس ادارے کا نمبر"],
  "tax.save": ["Save", "محفوظ کریں"],
  "tax.entered": ["The number is saved.", "نمبر محفوظ ہو گیا۔"],
  "tax.again": ["Send again", "دوبارہ بھیجیں"],
  "tax.again-refused": ["The tax authority refused this bill. Send it again once the reason is gone.", "ٹیکس ادارے نے یہ بل مسترد کیا۔ وجہ دور ہونے کے بعد دوبارہ بھیجیں۔"],
  "tax.again-uncertain": ["The tax authority may already have this bill. Look there first. If you send it twice, you owe the tax twice.", "ممکن ہے یہ بل ٹیکس ادارے کے پاس پہنچ چکا ہو۔ پہلے وہاں دیکھیں۔ دو بار بھیجنے پر ٹیکس بھی دو بار دینا ہو گا۔"],
  "tax.not-there": ["It is not there. Send again", "وہاں نہیں ہے۔ دوبارہ بھیجیں"],
  "tax.sent-again": ["The bill is sent again.", "بل دوبارہ بھیجا جا رہا ہے۔"],
  "tax:tax.sale-waits": ["Waits until the bill it belongs to has a number.", "اصل بل کا نمبر آنے کا انتظار ہے۔"],
  "tax:tax.registration-mixed": ["The number of this counter was used for testing and for real sales. Please tell support.", "اس کاؤنٹر کا نمبر آزمائش اور اصل سیل دونوں میں استعمال ہوا۔ سپورٹ کو بتائیں۔"],
  "tax:tax.registration-missing": ["The tax authority's number for this counter is missing or wrong. Please tell support.", "اس کاؤنٹر کا ٹیکس ادارے والا نمبر موجود نہیں یا غلط ہے۔ سپورٹ کو بتائیں۔"],
  "tax:tax.classification-missing": ["The tax code of something on this bill is missing or wrong. Please tell support.", "اس بل کی کسی چیز کا ٹیکس کوڈ موجود نہیں یا غلط ہے۔ سپورٹ کو بتائیں۔"],
  "tax:tax.connector-missing": ["This program cannot send to this tax authority. Please tell support.", "یہ پروگرام اس ٹیکس ادارے کو نہیں بھیج سکتا۔ سپورٹ کو بتائیں۔"],
  "tax:tax.service-off": ["The tax authority's program on this computer does not answer. It is tried again by itself.", "اس کمپیوٹر پر ٹیکس ادارے کا پروگرام جواب نہیں دے رہا۔ خود بخود دوبارہ کوشش ہو گی۔"],
  "tax:tax.no-answer": ["It was sent, but no answer came.", "بھیج دیا گیا، لیکن جواب نہیں آیا۔"],
  "tax:tax.answer-unclear": ["It was sent, but the answer was not clear.", "بھیج دیا گیا، لیکن جواب واضح نہیں تھا۔"],
  "tax:tax.restored": ["The records come from a backup, and this bill may have been sent after it was made.", "ریکارڈ بیک اپ سے لیا گیا ہے، ممکن ہے یہ بل اس کے بعد بھیجا جا چکا ہو۔"],
  "tax:tax.interrupted": ["The program stopped while it was being sent.", "بھیجتے وقت پروگرام بند ہو گیا۔"],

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

  // Printers
  "printers": ["Printers", "پرنٹر"],
  "sharing.start": ["Share over Wi-Fi", "وائی فائی پر شیئر کریں"],
  "sharing.stop": ["Stop sharing", "شیئر کرنا بند کریں"],
  "sharing.explain": ["Tablets in the same network can then connect after you approve them. Only do this in a Wi-Fi for staff with a password that guests do not know.", "پھر اسی نیٹ ورک کے ٹیبلٹ آپ کی منظوری کے بعد جڑ سکتے ہیں۔ یہ صرف عملے کے وائی فائی میں کریں، جس کا پاس ورڈ مہمانوں کو معلوم نہ ہو۔"],
  "sharing.no-network": ["It is shared, but this computer is in no network. Please check the Wi-Fi or the cable.", "شیئر آن ہے، مگر یہ کمپیوٹر کسی نیٹ ورک میں نہیں ہے۔ وائی فائی یا تار دیکھیں۔"],
  "refused:sharing.fixed": ["The program was started for everyone in the network. This can only be changed where it is started.", "پروگرام نیٹ ورک میں سب کے لیے شروع کیا گیا تھا۔ یہ صرف وہیں بدل سکتا ہے جہاں سے یہ شروع ہوتا ہے۔"],
  "printers.explain": ["Receipt printers in the network, or connected to the main computer if it uses the Windows app. Without one, the browser prints the receipts.", "نیٹ ورک میں موجود رسید پرنٹر، یا مرکزی کمپیوٹر سے جڑے پرنٹر اگر اس پر ونڈوز ایپ ہو۔ پرنٹر نہ ہو تو رسید براؤزر سے پرنٹ ہوتی ہے۔"],
  "printers.add": ["Add a printer", "پرنٹر شامل کریں"],
  "printers.name-hint": ["For example, Kitchen or Counter.", "مثلاً کچن یا کاؤنٹر۔"],
  "printers.connection": ["How it is connected", "کیسے جڑا ہے"],
  "printers.network": ["In the network, with an address", "نیٹ ورک میں، پتے کے ساتھ"],
  "printers.at-computer": ["At the main computer", "مرکزی کمپیوٹر کے ساتھ"],
  "printers.address": ["Address", "پتہ"],
  "printers.address-hint": ["Most printers print it themselves: switch it on while you hold the paper button.", "اکثر پرنٹر اسے خود پرنٹ کرتے ہیں: کاغذ کا بٹن دبا کر پرنٹر آن کریں۔"],
  "printers.paper": ["Paper", "کاغذ"],
  "paper.80mm": ["80 mm, wide", "80 ملی میٹر، چوڑا"],
  "paper.58mm": ["58 mm, narrow", "58 ملی میٹر، تنگ"],
  "printers.test": ["Test page", "ٹیسٹ پیج"],
  "printers.test-sent": ["Sent. Please look at the printer.", "بھیج دیا گیا۔ پرنٹر پر دیکھیں۔"],
  "printers.work": ["Orders on paper", "کاغذ پر آرڈر"],
  "printers.receipts": ["Receipts", "رسیدیں"],
  "printers.receipts-hint": ["Where the receipts of each device come out.", "ہر ڈیوائس کی رسید کہاں سے نکلے۔"],
  "printers.none": ["No printer", "کوئی پرنٹر نہیں"],
  "printers.drawer": ["The cash drawer of this device is connected to that printer", "اس ڈیوائس کا کیش دراز اسی پرنٹر سے جڑا ہے"],
  "printer.Off": ["cannot be reached", "سے رابطہ نہیں"],
  "printer.Off.do": ["Check that it is switched on and that its cable is in. What waits is printed by itself afterwards.", "دیکھیں کہ پرنٹر آن ہے اور تار لگی ہے۔ جو باقی ہے وہ خود بخود پرنٹ ہو جائے گا۔"],
  "printer.NoPaper": ["no paper", "کاغذ ختم"],
  "printer.NoPaper.do": ["Put in a new roll. What waits is printed by itself afterwards.", "نیا رول ڈالیں۔ جو باقی ہے وہ خود بخود پرنٹ ہو جائے گا۔"],
  "printer.Open": ["the cover is open", "ڈھکن کھلا ہے"],
  "printer.Open.do": ["Close the cover. What waits is printed by itself afterwards.", "ڈھکن بند کریں۔ جو باقی ہے وہ خود بخود پرنٹ ہو جائے گا۔"],
  "printer.Broken": ["reports a fault", "میں خرابی ہے"],
  "printer.Broken.do": ["Switch it off, take out any paper that is stuck, and switch it on again.", "پرنٹر بند کریں، پھنسا ہوا کاغذ نکالیں اور دوبارہ آن کریں۔"],
  "printer.Interrupted": ["stopped in the middle", "درمیان میں رک گیا"],
  "printer.Interrupted.do": ["Look at what came out. An order comes again and says REPRINT. If nothing comes, a manager can print a test page under Settings, and then the orders follow. A receipt can be given out again under Bills.", "دیکھیں کیا پرنٹ ہوا۔ آرڈر دوبارہ آئے گا اور اس پر REPRINT لکھا ہو گا۔ کچھ نہ آئے تو مینیجر ترتیبات سے ٹیسٹ پیج پرنٹ کرے، پھر آرڈر بھی آ جائیں گے۔ رسید بل کے صفحے سے دوبارہ دی جا سکتی ہے۔"],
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
  "receipt.waiting": ["Waiting for the tax number…", "ٹیکس نمبر کا انتظار ہے…"],
  "receipt.missing": ["The payment is saved. Press Print to get the receipt.", "ادائیگی محفوظ ہے۔ رسید کے لیے پرنٹ دبائیں۔"],

  "approval-locked": ["Too many wrong PINs. Please wait a while.", "بہت زیادہ غلط پن۔ کچھ دیر انتظار کریں۔"],

  // Bills
  "bills": ["Bills", "بل"],
  "bills.day": ["Day", "دن"],
  "bills.find": ["Number, {item} or name", "نمبر، {item} یا نام"],
  "bills.none": ["No bills on this day.", "اس دن کوئی بل نہیں۔"],
  "bills.not-found": ["No bill like this.", "ایسا کوئی بل نہیں۔"],
  "bills.return": ["Return", "واپسی"],
  "bills.returned": ["{count} came back", "{count} واپس آئے"],
  "bills.take-back": ["Take back", "واپس لیں"],
  "bills.receipt-again": ["Receipt again", "رسید دوبارہ"],
  "bills.of": ["at most {count}", "زیادہ سے زیادہ {count}"],
  "bills.why": ["Why?", "وجہ؟"],
  "bills.how": ["Paid back as", "واپسی کا طریقہ"],
  "bills.pay-back": ["Pay back", "رقم واپس کریں"],
  "bills.give": ["Give back in cash", "نقد واپس دیں"],
  "bills.approval": ["Paying money back needs a manager. The owner sees it in a report.", "رقم واپس کرنے کے لیے مینیجر ضروری ہے۔ مالک اسے رپورٹ میں دیکھے گا۔"],

  // Cash
  "cash": ["Cash", "نقدی"],
  "cash.day": ["Cash of {date}", "{date} کی نقدی"],
  "cash.this-drawer": ["This drawer", "یہ دراز"],
  "cash.OpeningFloat": ["Enter opening cash", "شروع کی نقدی لکھیں"],
  "cash.OpeningFloat-hint": ["The change that is in the drawer before the first sale.", "پہلی فروخت سے پہلے دراز میں موجود رقم۔"],
  "cash.PaidIn": ["Cash in", "نقدی ڈالیں"],
  "cash.PaidIn-hint": ["Money that was put into the drawer, but not for a sale.", "وہ رقم جو فروخت کے علاوہ دراز میں ڈالی گئی۔"],
  "cash.PaidOut": ["Cash out", "نقدی نکالیں"],
  "cash.open-drawer": ["Open the drawer", "دراز کھولیں"],
  "cash.open-drawer-hint": ["For example, to change a note. The owner can see each time.", "مثلاً کھلے پیسے دینے کے لیے۔ مالک ہر بار دیکھ سکتا ہے۔"],
  "cash.PaidOut-hint": ["Money that was taken out, for example for gas or vegetables.", "وہ رقم جو نکالی گئی، مثلاً گیس یا سبزی کے لیے۔"],
  "cash.amount": ["Amount", "رقم"],
  "cash.amount-wrong": ["Please type an amount such as 500 or 500.50.", "رقم یوں لکھیں: 500 یا 500.50"],
  "cash.close": ["Close the day", "دن بند کریں"],
  "cash.close-hint": ["Count first. The expected amount is shown afterwards.", "پہلے گنیں۔ متوقع رقم بعد میں دکھائی جائے گی۔"],
  "cash.open-orders": ["Not paid yet: {count}. These orders stay open for the next day.", "ابھی ادا نہیں ہوئے: {count}۔ یہ آرڈر اگلے دن کے لیے کھلے رہیں گے۔"],
  "cash.count": ["Count", "گنیں"],
  "cash.not-counted": ["Not counted yet", "ابھی نہیں گنا"],
  "cash.counted": ["Counted: {amount}", "گنا گیا: {amount}"],
  "cash.count-hint": ["How many of each note, or type the total below.", "ہر نوٹ کی تعداد لکھیں، یا نیچے کل رقم لکھیں۔"],
  "cash.counted-total": ["Counted altogether", "کل گنی گئی رقم"],
  "cash.count-done": ["Counted", "گن لیا"],
  "cash.close-sure": ["{date} is closed for good. New sales count for the next day, and the cash cannot be counted again.", "{date} ہمیشہ کے لیے بند ہو جائے گا۔ نئی فروخت اگلے دن میں شمار ہوگی، اور نقدی دوبارہ نہیں گنی جا سکے گی۔"],
  "cash.closed": ["{date} is closed", "{date} بند ہو گیا"],
  "cash.exact": ["Exactly right", "بالکل درست"],
  "cash.missing": ["{amount} missing", "{amount} کم"],
  "cash.too-much": ["{amount} too much", "{amount} زیادہ"],
  "cash.expected": ["Expected: {amount}", "متوقع: {amount}"],
  "cash.to-reports": ["Reports of this day", "اس دن کی رپورٹیں"],
  "cash.next-day": ["Go on to the next day", "اگلے دن پر جائیں"],

  // Reports
  "reports": ["Reports", "رپورٹیں"],
  "reports.from": ["From", "سے"],
  "reports.to": ["To", "تک"],
  "reports.today": ["Today", "آج"],
  "reports.yesterday": ["Yesterday", "کل گزشتہ"],
  "reports.week": ["7 days", "7 دن"],
  "reports.month": ["This month", "یہ مہینہ"],
  "reports.empty": ["Nothing in this time.", "اس عرصے میں کچھ نہیں۔"],
  "report.SalesSummary": ["Sales of each day", "ہر دن کی فروخت"],
  "report.Payments": ["Ways of paying", "ادائیگی کے طریقے"],
  "report.Tax": ["Tax", "ٹیکس"],
  "report.DailyClosing": ["Cash of each day", "ہر دن کی نقدی"],
  "report.Exceptions": ["Discounts, returns, cancellations", "رعایت، واپسی، منسوخی"],
  "report.SalesByItem": ["What was sold", "کیا بکا"],
  "report.Stock": ["Stock", "اسٹاک"],
  "report.UnmatchedMoney": ["Money that does not fit", "رقم جس کا حساب نہیں ملتا"],
  "column.BusinessDate": ["Day", "دن"],
  "column.Sales": ["Sales", "فروخت"],
  "column.Returns": ["Returns", "واپسی"],
  "column.Discount": ["Discount", "رعایت"],
  "column.Net": ["Before tax", "ٹیکس سے پہلے"],
  "column.Tax": ["Tax", "ٹیکس"],
  "column.Total": ["Total", "کل"],
  "column.Bills": ["Bills", "بل"],
  "column.Quantity": ["Quantity", "تعداد"],
  "column.Item": ["Name", "نام"],
  "column.PaymentMethod": ["Paid by", "ادائیگی"],
  "column.Received": ["Received", "وصول"],
  "column.GivenBack": ["Given back", "واپس دیا"],
  "column.InvoiceNumber": ["Bill", "بل نمبر"],
  "column.Reference": ["Reference", "حوالہ نمبر"],
  "column.NotReceived": ["Has not arrived", "نہیں پہنچی"],
  "column.NotKnown": ["Without a bill", "بغیر بل کے"],
  "column.TaxRate": ["Rate", "شرح"],
  "column.WithoutTaxNumber": ["Without a tax number", "ٹیکس نمبر کے بغیر"],
  "column.Operator": ["Who", "کون"],
  "column.Exception": ["What", "کیا"],
  "column.Count": ["How often", "کتنی بار"],
  "column.Amount": ["Amount", "رقم"],
  "column.CashHolder": ["Drawer or person", "دراز یا فرد"],
  "column.OpeningFloat": ["Opening cash", "شروع کی نقدی"],
  "column.Refunds": ["Paid back", "واپس کی گئی رقم"],
  "column.PaidIn": ["Cash in", "نقدی ڈالی"],
  "column.PaidOut": ["Cash out", "نقدی نکالی"],
  "column.Expected": ["Expected", "متوقع"],
  "column.Counted": ["Counted", "گنا گیا"],
  "column.Difference": ["Difference", "فرق"],
  "column.StockTag": ["Batch or serial number", "بیچ یا سیریل نمبر"],
  "column.Location": ["Where", "کہاں"],
  "column.Unit": ["Unit", "اکائی"],
  "column.Before": ["Before", "پہلے"],
  "column.In": ["In", "آیا"],
  "column.Out": ["Out", "گیا"],
  "column.OnHand": ["Now", "اب"],
  "exception.Discount": ["Discount", "رعایت"],
  "exception.LowerPrice": ["Lower price", "کم قیمت"],
  "exception.Return": ["Return", "واپسی"],
  "exception.Cancellation": ["Cancelled", "منسوخ"],
  "exception.DuplicateReceipt": ["Receipt given out again", "رسید دوبارہ دی گئی"],
  "exception.DrawerOpened": ["Drawer opened without a sale", "بغیر فروخت دراز کھولی گئی"],

  // Refusals that people can meet. All others show the engine's own words.
  "refused:permission.missing": ["You may not do this. Please ask a manager.", "آپ کو اس کی اجازت نہیں۔ مینیجر سے کہیں۔"],
  "refused:order.finished": ["This order is already paid or cancelled.", "یہ آرڈر ادا یا منسوخ ہو چکا ہے۔"],
  "refused:order.address-missing": ["A delivery needs an address.", "ڈیلیوری کے لیے پتہ ضروری ہے۔"],
  "refused:order.step-impossible": ["This is not possible any more.", "اب یہ ممکن نہیں۔"],
  "refused:pin.invalid": ["A PIN has 4 to 8 digits.", "پن میں 4 سے 8 ہندسے ہوتے ہیں۔"],
  "refused:item.code-used": ["This code is already used.", "یہ کوڈ پہلے سے استعمال میں ہے۔"],
  "refused:sale.exists": ["This is already paid.", "یہ ادا ہو چکا ہے۔"],
  "refused:closing.day-closed": ["This day is already closed.", "یہ دن پہلے ہی بند ہو چکا ہے۔"],
  "refused:closing.count-missing": ["Someone else has cash of this day too. Please count again.", "کسی اور کے پاس بھی اس دن کی نقدی ہے۔ دوبارہ گنیں۔"],
  "refused:return.other-mode": ["This was sold while the program was being tried out. It cannot be returned as a real sale.", "یہ پروگرام آزماتے وقت بیچا گیا تھا۔ اسے اصل سیل کے طور پر واپس نہیں کیا جا سکتا۔"],
  "refused:return.too-much": ["Some of this was already returned.", "اس میں سے کچھ پہلے ہی واپس ہو چکا ہے۔"],
  "refused:settlement.period-too-long": ["Please choose at most 3 months.", "زیادہ سے زیادہ 3 مہینے منتخب کریں۔"],
  "refused:report.dates-invalid": ["The first day is after the last day.", "پہلا دن آخری دن کے بعد ہے۔"],
  "refused:document.not-paid": ["The total has changed. Please take the payment again.", "کل رقم بدل گئی ہے۔ ادائیگی دوبارہ لیں۔"],
  "refused:request.too-many": ["Too many attempts. Please wait a minute.", "بہت زیادہ کوششیں۔ ایک منٹ انتظار کریں۔"],
  "refused:device.name-missing": ["Please give a name.", "نام لکھیں۔"],
  "refused:device.station-used": ["This code belongs to another device.", "یہ کوڈ دوسری ڈیوائس کا ہے۔"],
  "refused:settings.managed-in-cloud": ["This is changed online now, not here. The change then comes to all tablets by itself.", "یہ اب یہاں نہیں بلکہ آن لائن تبدیل ہوتا ہے۔ تبدیلی پھر خود بخود تمام ٹیبلٹس پر آ جاتی ہے۔"],
  "refused:tax.nothing-to-decide": ["This bill needs no decision any more.", "اس بل پر اب کسی فیصلے کی ضرورت نہیں۔"],
  "refused:tax.number-invalid": ["This is not a number of the tax authority. It has at least 10 digits.", "یہ ٹیکس ادارے کا نمبر نہیں۔ اس میں کم از کم 10 ہندسے ہوتے ہیں۔"],
  "refused:tax.number-used": ["Another bill already has this number.", "یہ نمبر پہلے ہی کسی دوسرے بل کا ہے۔"],
  "refused:printer.name-invalid": ["Please give the printer a short name.", "پرنٹر کو چھوٹا سا نام دیں۔"],
  "refused:printer.name-used": ["Another printer already has this name.", "یہ نام دوسرے پرنٹر کا ہے۔"],
  "refused:printer.address-invalid": ["This is not an address of a printer. It looks like 192.168.1.50.", "یہ پرنٹر کا پتہ نہیں۔ پتہ 192.168.1.50 جیسا ہوتا ہے۔"],
  "refused:printer.address-used": ["Another printer already has this address.", "یہ پتہ دوسرے پرنٹر کا ہے۔"],
  "refused:settings.code-invalid": ["A code has 1 to 10 capital letters or digits.", "کوڈ میں 1 سے 10 بڑے حروف یا ہندسے ہوتے ہیں۔"],
};

let language = "en";
let labels = {};

// A part of the program adds its own words. One that is already there would silently change another page.
export function addWords(more) {
  const repeated = Object.keys(more).filter(key => key in words);
  if (repeated.length) throw new Error(`These words exist already: ${repeated.join(", ")}`);
  Object.assign(words, more);
}

export const allWords = () => words;
export const isKnown = key => key in words;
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
