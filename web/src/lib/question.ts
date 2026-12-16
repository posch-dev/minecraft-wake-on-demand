// a yes or no question before something happens
export interface Question {
  title: string;
  // what it is about (a name, a file), framed; titles are capitals only and would change it
  subject?: string;
  text?: string;
  yes: string;
  danger?: boolean;
}

export interface Ask extends Question {
  run: () => void;
}
