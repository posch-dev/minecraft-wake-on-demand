interface ChangeParts {
  label: string;
  from?: string;
  to?: string;
  note?: string;
}

// "Label: old -> new", more lines = a note; anything else stays whole as the label
export function splitChange(change: string): ChangeParts {
  const m = /^(.+?): (.*?) -> (.*)(?:\n([^]*))?$/.exec(change);
  return m ? { label: m[1], from: m[2], to: m[3], note: m[4] } : { label: change };
}
