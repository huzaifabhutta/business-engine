import { type ReactNode, useCallback } from "react";
import { count, fromPaisa, rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { tell } from "../../../Pages/shared/words.js";
import type { send } from "../shared/engine";
import { dateAndTime } from "../shared/text";

export type Receipt = Awaited<ReturnType<typeof send<"IssueReceipt">>>;

const paisa = (amount: string): number => toPaisa(amount) ?? 0;

/** In the words and the language of the receipt, which stay as they were on the day of the sale. A module can add notes of its own. */
export function Paper({ receipt, logo }: { receipt: Receipt; logo: ImageBitmap | null }) {
  const word = (name: string): string => receipt.labels[name] ?? tell(receipt.language, receipt.labels, `receipt.${name}`);
  const taxes = new Map<string, number>();
  for (const line of receipt.lines) taxes.set(line.taxRatePercent, (taxes.get(line.taxRatePercent) ?? 0) + paisa(line.tax));
  const { header, taxResult } = receipt;
  return (
    <article className="receipt" lang={receipt.language} dir={receipt.language === "ur" ? "rtl" : "ltr"}>
      {logo && <Logo picture={logo} />}
      <h1>{header.businessName}</h1>
      <p>{header.siteName}</p>
      {header.address && <p>{header.address}</p>}
      {header.taxRegistration && <p>{word("TaxRegistration")} <bdi>{header.taxRegistration}</bdi></p>}
      {receipt.isTestMode && <p className="stamp">{word("TestMode")}</p>}
      {receipt.kind === "CreditNote" && <p className="stamp">{word("CreditNote")}</p>}
      {receipt.copyNumber > 1 && <p className="stamp">{word("Duplicate")} {receipt.copyNumber}</p>}
      <div className="receipt-rows">
        <Row name={word("InvoiceNumber")}>{receipt.invoiceNumber}</Row>
        <Row name={word("CompletedAt")}>{dateAndTime(receipt.completedAt)}</Row>
        <Row name={word("Operator")}>{header.operatorName}</Row>
        {receipt.customerName && <Row name={word("Customer")}>{receipt.customerName}</Row>}
        {receipt.notes.map(note => <Row key={note.label} name={word(note.label)}>{note.value}</Row>)}
      </div>
      <div className="receipt-rows receipt-lines">
        {receipt.lines.map((line, i) => <Line key={i} line={line} discountWord={word("Discount")} />)}
      </div>
      <div className="receipt-rows">
        <Row name={word("Net")}>{fromPaisa(paisa(receipt.net))}</Row>
        {[...taxes].map(([rate, tax]) => <Row key={rate} name={`${word("Tax")} ${count(rate)}%`}>{fromPaisa(tax)}</Row>)}
        <Row name={word("Total")} className="receipt-total">{rupees(paisa(receipt.total))}</Row>
        {receipt.due
          ? <Row name={`${word("Due")} · ${[...new Set(receipt.payments.map(p => word(`PaymentMethod.${p.method}`)))].join(", ")}`} className="receipt-due">{fromPaisa(paisa(receipt.due))}</Row>
          : receipt.payments.map((p, i) => <Row key={i} name={word(`PaymentMethod.${p.method}`)}>{fromPaisa(paisa(p.amount))}</Row>)}
      </div>
      {taxResult.taxNumber && <p>{word("TaxNumber")} <bdi>{taxResult.taxNumber}</bdi></p>}
      <p>{word(`TaxStatus.${taxResult.status}`)}</p>
      {receipt.labels.Closing && <p className="receipt-closing">{receipt.labels.Closing}</p>}
    </article>
  );
}

const Row = ({ name, className, children }: { name: string; className?: string; children: ReactNode }) =>
  <div className={className}><span>{name}</span><span dir="ltr">{children}</span></div>;

function Line({ line, discountWord }: { line: Receipt["lines"][number]; discountWord: string }) {
  return (
    <>
      <Row name={line.name}>{fromPaisa(paisa(line.total) - paisa(line.tax))}</Row>
      {line.secondName && <small><bdi>{line.secondName}</bdi></small>}
      <small>
        <bdi dir="ltr">{`${count(line.quantity)} × ${fromPaisa(paisa(line.unitPrice))}`}</bdi>
        {paisa(line.discount) > 0 && <> · {discountWord} <bdi>{fromPaisa(paisa(line.discount))}</bdi></>}
      </small>
    </>
  );
}

/** On a canvas, because a page may not load anything that has no address. It is there at once, so that it is also on paper. */
function Logo({ picture }: { picture: ImageBitmap }) {
  const draw = useCallback((canvas: HTMLCanvasElement | null) => canvas?.getContext("2d")!.drawImage(picture, 0, 0), [picture]);
  return <canvas ref={draw} width={picture.width} height={picture.height} />;
}
