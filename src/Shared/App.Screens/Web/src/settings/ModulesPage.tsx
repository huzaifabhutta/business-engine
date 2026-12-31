// What the business uses of the program, and what happens without each part.

import { goTo, mayOpen } from "../../../Pages/shared/applications.js";
import type { PartGuide } from "../frame/pages";
import { useChanges } from "../shared/changes";
import { type Answer, ask, send } from "../shared/engine";
import { ActionButton } from "../shared/Form";
import { say } from "../shared/messages";
import { useAnswer } from "../shared/useAnswer";
import { isKnown, t, type Word } from "../shared/words";
import { elsewhereText, isChangedElsewhere } from "./managed";

type Part = Answer<"ReadParts">[number];

const nameOf = (part: string) => t(`part.${part}` as Word);

/** Something that the business cannot do without has no words for what happens then. */
const isRequired = (part: Part) => !isKnown(`part.${part.name}.without`);

export function ModulesPage({ guide }: { guide: PartGuide }) {
  const [known, readAgain] = useAnswer(async () => {
    const [parts, profile] = await Promise.all([ask("ReadParts"), ask("ReadSiteProfile")]);

    // Modules for other kinds of business have no words here.
    return { parts: parts.filter(part => isKnown(`part.${part.name}`)), isFixed: isChangedElsewhere(profile) };
  }, 5000);

  // Whoever waits for the last open one to be finished sees it at once.
  useChanges(readAgain);
  if (!known) return null;
  const isOff = (name?: string) => known.parts.some(part => part.name === name && !part.isOn);
  return (
    <section>
      <h1>{t("modules")}</h1>
      <p className="hint">{known.isFixed ? elsewhereText() : t("modules.explain")}</p>
      <div className="rows">
        {known.parts.map(part => {
          const needed = guide.needs[part.name];
          return <PartRow key={part.name} part={part} needed={isOff(needed) ? needed : undefined} place={guide.places[part.name]} isFixed={known.isFixed} whenChanged={readAgain} />;
        })}
      </div>
    </section>
  );
}

interface PartRowProps {
  part: Part;

  /** Another part that this one cannot do without, and that is switched off. */
  needed?: string;

  /** The page that shows what is still open. */
  place?: string;
  isFixed: boolean;
  whenChanged: () => Promise<void>;
}

function PartRow({ part, needed, place, isFixed, whenChanged }: PartRowProps) {
  const name = nameOf(part.name);
  const isInUse = part.stillOpen.length > 0;
  const change = async () => {
    const isOn = !part.isOn;
    try {
      await (part.isModule ? send("SwitchModule", { module: part.name, isOn }) : send("SwitchPart", { part: part.name, isOn }));
      say(t(isOn ? "modules.switched-on" : "modules.switched-off", { name }));
    } finally { await whenChanged(); }
  };
  return (
    <div className="row part" data-part={part.name}>
      <div>
        <strong>{name}</strong>
        <small>{isRequired(part) ? t("modules.required") : t("modules.without", { effect: t(`part.${part.name}.without` as Word) })}</small>
        {needed && <small className="reason">{t("modules.needs", { name: nameOf(needed) })}</small>}
        {isInUse && !isRequired(part) && (
          <p className="reason">
            {t(`part.${part.name}.open` as Word, { names: part.stillOpen.join(", ") })}
            {place && mayOpen(place) && <button type="button" onClick={() => goTo(place)}>{t("modules.show-open")}</button>}
          </p>
        )}
      </div>
      {isRequired(part) ? <span>{t("modules.always-on")}</span> : (
        <ActionButton role="switch" className="on-off" aria-checked={part.isOn && !needed} aria-label={name}
          disabled={isFixed || Boolean(needed) || (part.isOn && isInUse)} run={change} />
      )}
    </div>
  );
}
