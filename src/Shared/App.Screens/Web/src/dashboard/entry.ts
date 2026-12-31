/** Something that somebody can do something about. It is gone when that is done. */
export interface Entry {
  key: string;
  title: string;
  detail?: string | null;

  /** What the button says. Without one, it can only be done at the site. */
  action?: string;
  run?: () => void;
}
