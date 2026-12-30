// The same invented restaurant for all screens. Wednesday, 30 December 2026, 8:40 pm.
const n=v=>(v<0?'−':'')+Math.abs(Math.round(v)).toLocaleString('en-US'),esc=v=>String(v).replace(/[&<>"]/g,c=>`&#${c.charCodeAt(0)};`);
const cats={pop:['Popular','مقبول','#191a1a'],karahi:['Karahi','کڑاہی','var(--karahi)'],bbq:['BBQ','باربی کیو','var(--bbq)'],tandoor:['Tandoor','تندور','var(--tandoor)',1],rice:['Rice','چاول','var(--rice)'],drinks:['Drinks','مشروبات','var(--drinks)'],sweet:['Sweets','میٹھا','var(--sweet)']};
// id, category, English, Urdu, price or [half, full], popular
const D=[['ck','karahi','Chicken Karahi','چکن کڑاہی',[950,1800],1],['mk','karahi','Mutton Karahi','مٹن کڑاہی',[1750,3400],1],['wk','karahi','White Karahi','وائٹ کڑاہی',[1050,1980],1],['ph','karahi','Paneer Handi','پنیر ہانڈی',[890,1650]],['ch','karahi','Chicken Handi','چکن ہانڈی',[920,1750]],['dm','karahi','Daal Makhni','دال مکھنی',620],
['sk','bbq','Seekh Kebab','سیخ کباب',780,1],['mb','bbq','Malai Boti','ملائی بوٹی',920,1],['ct','bbq','Chicken Tikka','چکن تکہ',540,1],['mc','bbq','Mutton Chops','مٹن چانپ',1450,1],['rk','bbq','Reshmi Kebab','ریشمی کباب',840,1],
['na','tandoor','Naan','نان',40,1],['rn','tandoor','Roghni Naan','روغنی نان',90,1],['gn','tandoor','Garlic Naan','گارلک نان',110,1],['tr','tandoor','Tandoori Roti','تندوری روٹی',30,1],
['cb','rice','Chicken Biryani','چکن بریانی',480,1],['mp','rice','Mutton Pulao','مٹن پلاؤ',890,1],['pr','rice','Plain Rice','سادہ چاول',220],
['mm','drinks','Mint Margarita','منٹ مارگریٹا',280,1],['sl','drinks','Sweet Lassi','میٹھی لسی',240,1],['sd','drinks','Soft Drink','کولڈ ڈرنک',120,1],['mw','drinks','Mineral Water','منرل واٹر',90,1],['tea','drinks','Doodh Patti','دودھ پتی',130,1],
['kf','sweet','Kulfa Falooda','قلفہ فالودہ',350,1],['gj','sweet','Gulab Jamun','گلاب جامن',220,1],['kh','sweet','Kheer','کھیر',260]];
const dishOf=id=>D.find(d=>d[0]==id),priceOf=(id,q=1,z=0)=>{const p=dishOf(id)[4];return(Array.isArray(p)?p[z]:p)*q},nameOf=(id,z)=>dishOf(id)[2]+(Array.isArray(dishOf(id)[4])?z?', full':', half':'');
const sumOf=l=>l.reduce((s,x)=>s+priceOf(...x),0),CASH=.16,CARD=.08;
// Net sales by hour from noon, today and last Wednesday
const HOURS=[18400,41250,52300,30900,17800,14650,26400,58900,71200],BEFORE=[16900,38200,49800,33100,19500,15200,23900,49700,62800,74500,51300,22400];
const NET=HOURS.reduce((a,b)=>a+b),NETB=BEFORE.slice(0,HOURS.length).reduce((a,b)=>a+b),ORDERS=148,ORDERSB=137;
const SHARE={karahi:.38,bbq:.24,rice:.14,drinks:.10,tandoor:.09,sweet:.05};
const PAID=[['Cash',.46,CASH],['Card',.31,CARD],['Raast',.15,CARD],['Wallets',.08,CARD]].map(([k,s,t])=>[k,Math.round(NET*s*(1+t))]);
const HELD=[['Bilal',8794,'Tables 1 and 8'],['Adeel',5243,'Table 6']],HELDALL=HELD.reduce((s,h)=>s+h[1],0),FLOAT=10000,OUT=[['Gas cylinder',3500,'2:15 pm'],['Vegetables',2200,'5:40 pm']];
const DRAWER=FLOAT+PAID[0][1]-HELDALL-OUT.reduce((s,o)=>s+o[1],0);
const NOTES=[[5000,'#8a6a12'],[1000,'#1f4489'],[500,'#2f6b3c'],[100,'#a8322c'],[50,'#6b4583'],[20,'#a3541a'],[10,'#3d6b55']];
// Every open order, as the kitchen sees it: number, who, kind, minutes, lines [dish, quantity, size, note, finished]
const TICKETS=[['9','Adeel','Table',52,[['mk',2,1],['mb',2,0,'',1],['rn',12],['sd',7,0,'',1]]],['44','Mrs Saeed','Delivery',34,[['mk',1,1],['sk',1,0,'',1],['rn',6]]],['3','Kiran','Table',18,[['mk',1,1],['sk',2],['rn',8],['mm',4,0,'',1]]],['10 + 11','Kiran','Table',14,[['ck',2,1],['mb',2],['rn',10],['sd',10,0,'',1]]],['45','Mr Rashid','Pickup 9:00',11,[['ck',1,1],['na',6]]],['5','Kiran','Table',8,[['cb',2],['sl',2]]],['7','Bilal','Table',4,[['ck',1,1,'Less spicy'],['rn',4]]],['43','Usman','Takeaway',3,[['ct',2],['gn',2],['sl',2]]]];
const READY=[['2','Bilal','Table',24,[['ck',1,1],['rn',4],['sd',3]]],['47','Hamid','Takeaway',9,[['cb',3],['sd',3]]]];
// Sent from a guest's phone. Nothing reaches the kitchen before staff accept it.
const REQUEST=['6',[['cb',2],['sl',2]]];
// Sold today: dish, half or single, full, cost of half or single, cost of full
const SOLD=[['ck',9,24,480,910],['mk',4,9,1150,2260],['mb',29,0,430],['cb',51,0,190],['sk',28,0,420],['mc',12,0,930],['wk',5,8,560,1060],['ct',26,0,235],['mm',38,0,85],['mp',11,0,455],['kf',21,0,140],['rn',132,0,24]].map(([id,a,b,c,d=0])=>{const net=priceOf(id,a)+(b?priceOf(id,b,1):0),cost=a*c+b*d;return{id,qty:a+b,net,cost,margin:1-cost/net}}).sort((a,b)=>b.net-a.net);
const REC=PAID.reduce((s,p)=>s+p[1],0);
