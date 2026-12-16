import { useId } from "react";

import { InfoIcon } from "./info";
import { Switch } from "./switch";

export function SwitchField({ label, info, checked, onChange }: { label: string; info?: string; checked: boolean; onChange: (on: boolean) => void }) {
  const id = useId();
  return (
    <div className="flex min-h-11 items-center text-sm font-bold">
      <label htmlFor={id} className="cursor-pointer">
        {label}
      </label>
      {info && <InfoIcon about={label} text={info} />}
      <span className="ml-auto pl-3">
        <Switch id={id} label={label} checked={checked} onChange={onChange} />
      </span>
    </div>
  );
}
