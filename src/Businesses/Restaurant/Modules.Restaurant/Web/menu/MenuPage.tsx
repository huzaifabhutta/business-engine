import { useState } from "react";
import { CategoriesPart } from "./CategoriesPart";
import { ImportSheet } from "./ImportSheet";
import { ItemsPart } from "./ItemsPart";
import { ModifiersPart } from "./ModifiersPart";
import { StartingMenus } from "./StartingMenus";
import { categories, useMenu } from "./state";
import { t } from "../connection";

const parts = { items: ItemsPart, categories: CategoriesPart, modifiers: ModifiersPart };
type Part = keyof typeof parts;
const isPart = (name: string | undefined): name is Part => name !== undefined && name in parts;

export function MenuPage({ part }: { part: string | undefined }) {
  const readAgain = useMenu();
  const [isImporting, setImporting] = useState(false);
  const chosen = isPart(part) ? part : "items";
  const Content = parts[chosen];
  return (
    <>
      <h1>{t("menu")}</h1>
      {categories().length === 0 && chosen === "items" ? <StartingMenus readAgain={readAgain} onImport={() => setImporting(true)} /> : (
        <>
          <nav className="tabs" aria-label={t("menu")}>
            {(Object.keys(parts) as Part[]).map(name => <a key={name} href={name === "items" ? "#/menu" : `#/menu/${name}`} aria-current={name === chosen ? "page" : undefined}>{t(`menu.${name}`)}</a>)}
          </nav>
          <Content readAgain={readAgain} onImport={() => setImporting(true)} />
        </>
      )}
      {isImporting && <ImportSheet readAgain={readAgain} onClose={() => setImporting(false)} />}
    </>
  );
}
