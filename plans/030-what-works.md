# 030 What works and what does not

Status: done
Depends on: 029
Requirements: RPT-11, RPT-12, RPT-13
Needs from owner: none

## Problem

The reports show tables, and the owner has to find out what they mean. Nobody compares this month with the last one, sees that a kitchen became slower, or notices a dish that nobody orders. Nothing says which dishes earn money, because the program does not know what a dish costs.

## What to build

- A page that says in plain sentences what works and what does not, in English and Urdu, with the figures behind each sentence
- Reports by weekday and hour, of the time that kitchens need, and of the profit of each dish
- What a dish costs, as one rough amount that the owner types. No recipes and no ingredient stock
- A summary of the last week on the owner's phone

**Not in this plan:** sending the summary as a message, because that needs the hosting of plan 024. Recipes and ingredient stock, which the owner has put aside.

## Acceptance criteria

- [x] AC-1: A page says for the last 4 weeks or the last week what works and what does not, compared with the same time before, in English and Urdu
- [x] AC-2: Each sentence shows its figures and opens the report that they come from, and both agree
- [x] AC-3: With too few sales, or with days missing in one of the two periods, nothing is compared and the page says why
- [x] AC-4: Reports show sales by weekday and hour, and how long each kitchen usually needs
- [x] AC-5: Dishes that hardly anybody orders are named, but not those that are new on the menu
- [x] AC-6: An owner types what a dish costs, sees the profit of each dish, and is told which ones earn little. Nobody else can see this
- [x] AC-7: Someone with far more cancellations, discounts or returns than others is only named after enough bills, and in words that accuse nobody
- [x] AC-8: The owner's phone shows a summary of the last whole week for each branch
- [x] AC-9: Another kind of business gets the general sentences without any code of the restaurant

## Design

- **The engine judges, a module adds.** `Engine.Contracts.Findings` has `Finding` (a name, good, bad or a notice, whom or what it is about, a value and what it is compared with, and the report that shows more) and `IFindingSource`. The query `ReadFindings` asks the engine's own sources and those of the active modules, as `ListReports` does with reports.
- **Figures are counted once.** One pass over the sales of each period gives `PeriodFigures`: bills, totals, items, hours and people. All sources read these, so nothing is read twice and the memory stays small.
- **`Yardstick`** holds the two rules that decide whether a difference is worth a sentence, in whole numbers. It is in the contracts, so that modules judge like the engine. What counts are bills, not pieces, so one wedding with 200 naan is no trend.
- **Whole weeks only**, 1 or 4, ending with the last finished day, so that both periods have the same weekdays. If they differ in the number of days with sales, nothing is compared, and the answer says so.
- **The engine finds** changes of sales, items and hours, the busiest time, and people with unusually many exceptions. **The restaurant finds** slow kitchens, dishes that hardly anybody orders, waiters with many cancelled dishes, and dishes that earn little.
- **New facts:** the time of a sale in `SaleRecord`, the number of bills in the reports by item, the business day of a kitchen ticket, and the day on which a dish came onto the menu.
- **Costs** have their own table and permission (owner). They are not part of the menu, which every waiter's tablet reads. Profit uses the cost of today, also for older sales.
- **Pages:** `findings.js` for managers and owners, and a card on the owner's first page. The Windows app gets the new reports, but not the page.
- **Not built:** messages, forecasts, advice about prices, thresholds that can be changed, comparisons between branches.

## Tasks

### T1 Sales by weekday and hour
- [x] T1.1: A report shows bills and total by weekday and hour in the time of the site, and agrees with the other reports
- [x] T1.2: Sales after midnight count for the evening before, and come after its other hours

### T2 How long kitchens need
- [x] T2.1: A report shows for each kitchen how many orders it finished and how long it usually needed, by business day
- [x] T2.2: One order that was forgotten on the screen does not change that figure much, and minutes are never added up

### T3 What is worth saying
- [x] T3.1: The engine compares whole weeks, and names sales, items and hours only if the difference is clear
- [x] T3.2: With too few sales or missing days nothing is compared, and the answer says why
- [x] T3.3: A person is only named with at least three times as many exceptions for the same number of bills
- [x] T3.4: Only people who may see reports get an answer, and only for their sites

### T4 What a restaurant adds
- [x] T4.1: A kitchen that became slower or faster is named, and one that is much slower than the others
- [x] T4.2: Dishes that hardly anybody orders are named, but not those that are hidden or new
- [x] T4.3: A waiter whose orders are cancelled far more often is named, in the same way as T3.3

### T5 What dishes cost
- [x] T5.1: Only an owner can see and change what a dish costs, for each size
- [x] T5.2: A report shows cost and profit of each dish, and says nothing about dishes without a cost
- [x] T5.3: The dish that earns most and those that earn little are named, only to an owner

### T6 The page
- [x] T6.1: A page shows all sentences with their figures, good ones and bad ones apart, in both languages, on a phone and a PC
- [x] T6.2: A sentence opens its report for the same days, which shows the same figure
- [x] T6.3: An owner types the cost of a dish on the page of the menu

### T7 The last week on the phone
- [x] T7.1: The first page of an owner shows for each branch the total of the last whole week and what matters most, and says if days are missing

### T8 Eight weeks to try out
- [x] T8.1: The demonstration has enough weeks and invented changes to show each kind of sentence

## Result

Done on 2026-12-30. All nine criteria are measured by tests. The page, the cost of a dish and the last week on the phone are also tested in a real browser, and their pictures were looked at by eye.

- **Every sentence agrees with its report.** A test compares each of the 22 sentences of the demonstration with the report that it opens. All were also opened by hand in Chrome.
- **The demonstration** now has eight weeks with changes that were planted on purpose. For eight different start days, each kind of sentence appeared. It takes about 20 seconds, although it has four times as many days.
- **Mistakes made on purpose** were noticed: a wrong report behind a sentence, a missing sentence, a week that ends before its Sunday is over, a report of the wrong branch, and several in the rules.

Real mistakes found on the way, with their own tests:

- The screen of a kitchen read all tickets there ever were, and became slower every day
- The number of bills in the reports by dish was added up, which counted a bill once for each of its dishes
- The check before each commit looked at the format while the tests ran, so good changes were refused when the computer was busy

**Limits:**

- How long a kitchen needs, and whose orders are cancelled, is only known where the kitchen has a screen and marks orders as done. With only a printer, these sentences do not appear.
- A time of the day in a sentence is two hours long, and the report shows each hour, so two lines have to be added. For a quiet weekday, it is all its hours. A dish that was never ordered is not in the report at all.
- The cost of a dish is what the owner types. Extras have no cost, and older sales use the cost of today.
- The rules were chosen with care, but no real restaurant has tried them. No Urdu speaker has read the words.
- The test `The_cash_is_shown_although_a_newer_answer_is_still_on_its_way` of the Windows app failed once on a very busy computer, and then not in 50 more tries. The reason is not known.
