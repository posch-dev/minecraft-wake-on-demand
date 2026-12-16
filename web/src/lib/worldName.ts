export const validName = (n: string) => /^[A-Za-z0-9][A-Za-z0-9_-]{0,31}$/.test(n);

// a folder name has _ where people read a space
export const shownName = (n: string) => n.replaceAll("_", " ");
export const folderName = (typed: string) => typed.replaceAll(" ", "_");

export function freeName(taken: string[]) {
  let n = 1;
  while (taken.includes(n === 1 ? "world" : "world" + n)) n++;
  return n === 1 ? "world" : "world" + n;
}
