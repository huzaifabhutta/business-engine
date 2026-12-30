import { database, otherDatabase } from "../shared/engine";
import { t } from "../shared/words";

/** Stands above every page of the sandbox, so that nobody takes a sale there for a real one. */
export const EnvironmentBar = () => database()?.isTest ? <strong className="sandbox">{t("environment.notice")}</strong> : null;

/** The same in one word, for the bar that a narrow screen has at the top anyway. */
export const EnvironmentMark = () => database()?.isTest ? <strong className="sandbox-mark">{t("environment.sandbox")}</strong> : null;

/** Changes this device from real sales to the sandbox and back, while a manager has the sandbox on. */
export function EnvironmentSwitch() {
  const other = otherDatabase();
  if (!other) return null;
  const isTest = database()?.isTest === true;
  return (
    <nav className="environment" aria-label={t("environment")}>
      <a href={isTest ? other : undefined} aria-current={isTest ? undefined : "true"}>{t("environment.live")}</a>
      <a href={isTest ? undefined : other} aria-current={isTest ? "true" : undefined}>{t("environment.sandbox")}</a>
    </nav>
  );
}
