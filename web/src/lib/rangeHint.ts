export const rangeHint = (text: string, min: number, max: number) => {
  const n = Number(text);
  if (text.trim() === "" || Number.isNaN(n)) return undefined;
  return n > max ? `Highest is ${max}.` : n < min ? `Lowest is ${min}.` : undefined;
};
