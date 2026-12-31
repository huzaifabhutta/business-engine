// What guests say most about their food. Everything else is typed.

// Only the name of a category tells it. If it is wrong, the wish can still be typed.
const drinks = /drink|beverage|juice|tea|chai|coffee|shake|lassi|dessert|sweet|ice|مشروب|چائے|جوس|میٹھ|لسی/i;

export const isForDrinks = category => drinks.test(`${category?.name ?? ""} ${category?.secondName ?? ""}`);
