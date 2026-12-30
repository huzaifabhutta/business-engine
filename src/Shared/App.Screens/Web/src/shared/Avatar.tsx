/** The first letter of a name. */
export function Avatar({ name }: { name: string }) {
  const [letter] = name.trim();
  return <span className="avatar" aria-hidden="true">{letter?.toUpperCase()}</span>;
}
