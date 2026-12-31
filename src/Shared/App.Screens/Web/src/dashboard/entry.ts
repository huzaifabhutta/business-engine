/** Something that somebody can do something about. It has one action, and is gone when that is done. */
export interface Entry {
  key: string;
  title: string;
  detail?: string | null;

  /** What the button says. */
  action: string;
  run: () => void;
}
