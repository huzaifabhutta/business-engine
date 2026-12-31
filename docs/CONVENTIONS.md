# Coding Conventions and Design Principles

These follow Microsoft's C# conventions. Where possible they are enforced by `.editorconfig` and tests, not by memory.

## 1. C# conventions

| Subject | Rule |
|---|---|
| Names | `PascalCase` for types, methods, properties, constants and `static readonly` fields. `camelCase` for parameters and locals. `_camelCase` for private fields. `I` before interfaces |
| Words | Full words, using the engine names in specification 4.2. No abbreviations except common ones such as `Id` |
| Async | Methods end in `Async`, and take a `CancellationToken` last. Never block with `.Result` or `.Wait()` |
| Files | One main type per file, file name equals type name, file-scoped namespaces that match folders |
| Types | `sealed` unless made for inheritance. `record` for data, `class` for behaviour. Prefer data that cannot change |
| Nulls | Null checking on. `null` means *absent* and is never used for an error |
| `var` | When the type is clear from the right side |
| Visibility | `internal` unless another library needs it |
| Errors | An expected refusal throws `RefusedException` with a fixed code and a readable message, which cancels the whole command. Other exceptions are faults. Never catch and ignore |
| Time and IDs | From `TimeProvider` and an ID source that is passed in. Never `DateTime.Now` or `Guid.NewGuid()` in rules |
| Money | `Money` and `Quantity` types. Never `double` or `float` |
| Text | Compare codes with `StringComparison.Ordinal`. Format machine data with `InvariantCulture` |
| Comments | Explain *why*, not *what*. XML comments on everything in `Engine.Contracts` |
| Size | A method does one thing. If it needs section comments, split it |

## 2. Design principles

| Principle | What it means here |
|---|---|
| **Rules at the centre** | `Engine.Core` knows nothing about databases, screens or networks. They depend on it, never the other way round |
| **Open for extension** | New business types, tax authorities and reports are new classes behind existing interfaces, not new `if` branches |
| **One responsibility** | Each command has its own handler. No `Manager`, `Helper` or `Utils` classes |
| **Small interfaces** | A module sees only what it needs |
| **Separate changing from reading** | Commands change data and are checked. Queries and reports only read |
| **One owner for each fact** | Each record is changed in one place only (specification section 4) |
| **Make wrong states impossible** | Prefer a type that cannot hold a bad value over checking it everywhere |
| **Safe to repeat** | Every command and message can arrive twice without harm |
| **Composition over inheritance** | Combine small parts. No deep class families |

## 3. Keeping it simple

Easy to expand does not mean built for everything. More code is more to break.

- Add an interface only when there are two real implementations, or an outside boundary such as a database, printer or tax service.
- Add a general feature only when two business types need it (specification 10.3).
- No separate network services inside the engine. It is one program with clear internal boundaries, which can be split later if size demands it.
- Before adding a package, check that .NET does not already do it. Record the reason and licence.

## 4. Screens

- Pages for staff, kitchen and owner are made with React and TypeScript in `src/Shared/App.Screens/Web`. The usual build makes a few files of them, which are inside the program. Nothing is loaded from another address, and nobody needs Node.js where the program runs.
- A kind of business keeps its own React pages in a folder `Web` beside its `Pages`. Each `.tsx` file directly in it becomes one file at `/screens/react/<business>/`. It uses the shared parts through `@screens` and `@pages`, and the types of its own commands from `@generated/<business>`.
- The menu for guests, the first connection and the page for damaged records stay plain HTML and JavaScript in `Pages`: the first is opened over mobile data, and the other two must work when little else does. Older pages there move to React with the plan that renews them.
- The frame of every application except the one for guests is in `Web/src/frame`. A page gives it either `content` (React) or `open(place, args)` (without React). `close(isRedrawn)` stops timers. `isRedrawn` says that the same page opens again at once, for example in another language. `load` fetches the files of a page only when somebody opens it.
- Both kinds share one session and one word list. A React page imports `api.js`, `words.js` and `dom.js` from `Pages/shared`, and never copies them. It asks through `ask` and `send` in `shared/engine.ts`, whose types come from `docs/api/v1.json`.
- Shared parts are in `Web/src/shared`: `Form`, `Field`, `Choice`, `Sheet`, `useAnswer` and `useChanges`. No package for design, state, forms or addresses. Each new package needs a reason, a fixed version and a licence that `tools/check_packages.py` knows.
- A field keeps what was typed itself (`defaultValue`), so that nothing that arrives meanwhile can change it.
- In `App.Screens`, `Pages/shared` is for every business and application, and `Pages/apps/<name>` for one application. The pages of a kind of business are in its module, in `Modules.<Name>/Pages`, and are sent from `/screens/businesses/<module>/`. A site without the module does not send them. An application or a business imports only its own files and the shared ones, and shared files import neither. A test refuses anything else.
- No file in `src/Shared` or `src/Apps` names a kind of business or one of its words. A test searches for the words in `tests/Architecture.Tests/domain-words.txt`.
- A kind of business brings its own `words.js`, `icons.js` and `style.css`. `addWords` is for words that only it has, `adaptWords` for a shared word that it says in another way. `guest.js` does the same for guests.
- A kind of business without selling pages of its own gets the shared sale (`Web/src/sale`). It only says what is offered, through an `ICatalogSource`: versions such as sizes, and options. `WithOtherItems` offers everything else as it is. `ReadCatalog` and `PrepareLines` do the same for staff as for guests, so a page never makes a line, a name or a price itself.
- `business.json` of a module says what people call the kind of business, for which applications a kind of business has pages, and what each is called there. That name is also an address, such as `/waiter` for the application `staff`.
- A link to a page that may be in another application goes through `goTo` in `shared/applications.js`.
- Every colour, size and font is in `Pages/shared/look.css`, and nowhere else. The Windows app reads the same file through `ScreenLook`. A test finds any other colour.
- A colour says something: black is chosen or occupied, green takes money or finishes, blue is ready, amber waits, red is late or wrong. A word always says the same. The only exception is the colour that an owner gives a category: it helps to find an item, stands only on items and categories, and never says a state.
- Surfaces are flat: no frames, no rounded corners, no shadows. On a white surface, buttons are grey.
- The fonts are inside the program. `tools/build_fonts.py` makes them from the originals.
- Text goes into the page as text, through React or through `h()` in `dom.js`, never as HTML. A name typed by one person must not become code for another.
- Every word is in a word list in English and Urdu. Names of the trade such as *Cashier* come from the engine's labels.
- One term for one thing in every application, report and receipt: *Insights*, *Net sales*, *Refund*, *Void*, *Opening float*, *Pay in*, *Short* and *Over*, *Unavailable*, *Modifiers*, *Kitchen stations*, *Floor plan*. An *order* is what guests have, a *bill* is what they ask for, and an *invoice* is the tax document.
- Titles are nouns and buttons are verbs, in sentence case and without a point. No "please", no "we", no exclamation marks, no blame.
- An error says what happened, then what to do: "No connection. Nothing was lost. Press the button again."
- Urdu has the same formal register, and one Urdu term for one English term. `WordingTests` finds replaced terms in both languages.
- Amounts are counted in paisa as whole numbers. The engine sends them as text.
- What a person typed is kept until the engine has confirmed it, and only what was sent counts as confirmed.
- A new or changed page is played in Chrome by a test, and its pictures are looked at in tablet and desktop width, in both languages. `Readable.CheckAsync` measures it at 390, 768, 1024 and 1366 pixels: contrast, size of buttons, words that do not fit, and parts that are out of sight or cover each other. `SCREEN_PICTURES=folder` keeps them.

## 5. Tests

- Whoever changes what a site sends (a table, a column or an event) also adds a sample to `tests/App.Cloud.Sync.Tests/Samples`. A test writes it and says where. Released samples are never changed or deleted, because the cloud must accept every earlier version.
- A test name is a plain sentence that says what must be true: `Refuses_a_return_larger_than_the_sale`. Never a requirement code, a method name or a number.
- Which test proves which requirement is written in `docs/TRACEABILITY.md`, not in the test.
- Test behaviour through public commands, not private methods.
- Random tests print their seed, so a failure can be repeated.
- Speed tests go in the `Speed` collection, so they run alone and measure the code, not a busy computer.
- A bug is first reproduced by a failing test, then fixed.
