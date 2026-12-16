import { Combobox } from "@base-ui/react/combobox";
import { Select } from "@base-ui/react/select";
import { Check, ChevronDown } from "lucide-react";
import type { ReactNode } from "react";

import { cn } from "@/lib/cn";

const SEARCH_FROM = 9;

interface DropdownItem {
  value: string;
  label: string;
  slot?: ReactNode;
  badge?: ReactNode;
  last?: boolean;
}

interface Props {
  id?: string;
  label: string;
  items: DropdownItem[];
  value: string;
  onChange: (v: string) => void;
  disabled?: boolean;
  className?: string;
  children?: ReactNode;
}

const look = {
  trigger: "edge flex min-h-12 w-full cursor-pointer items-center gap-2 bg-raised px-2 text-left text-sm font-bold hover:bg-line data-disabled:cursor-not-allowed data-popup-open:edge-pressed",
  popup: "edge flex max-h-[min(24rem,var(--available-height))] min-w-[max(var(--anchor-width),15rem)] max-w-[calc(100vw-1rem)] flex-col bg-panel p-1.5 shadow-lg shadow-scrim transition-opacity duration-100 data-ending-style:opacity-0 data-starting-style:opacity-0",
  list: "min-h-0 overflow-y-auto",
  item: "flex min-h-12 cursor-pointer items-center gap-3 p-1 pr-2 text-sm font-bold outline-none data-highlighted:bg-line",
};

const itemClass = (i: DropdownItem) => cn(look.item, !i.slot && "pl-3", i.last && "mb-1.5 border-b-[3px] border-edge");
const slot = (i: DropdownItem) => i.slot && <span className="edge edge-pressed flex size-10 shrink-0 items-center justify-center bg-ground">{i.slot}</span>;
const tick = <Check className="size-5" strokeWidth={3} />;
const arrow = <ChevronDown className="ml-auto size-5 shrink-0 text-muted" />;

// list in the inventory look: every entry can have a slot with its picture; a long list gets a search field
export function Dropdown(props: Props) {
  return props.items.length < SEARCH_FROM ? <ShortList {...props} /> : <SearchList {...props} />;
}

const labelOf = ({ items, value }: Props) => <span className="truncate px-1">{items.find((i) => i.value === value)?.label ?? value}</span>;

function ShortList(props: Props) {
  const { id, label, items, value, onChange, disabled, className, children } = props;
  return (
    <Select.Root value={value} onValueChange={(v) => v !== null && v !== value && onChange(v)} items={items} disabled={disabled}>
      <Select.Trigger id={id} aria-label={label} className={cn(look.trigger, className)}>
        {children ?? labelOf(props)}
        {arrow}
      </Select.Trigger>
      <Select.Portal>
        <Select.Positioner sideOffset={4} alignItemWithTrigger={false} className="z-50">
          <Select.Popup className={look.popup}>
            <Select.List className={look.list}>
              {items.map((i) => (
                <Select.Item key={i.value} value={i.value} className={itemClass(i)}>
                  {slot(i)}
                  <Select.ItemText className="min-w-0 flex-1">{i.label}</Select.ItemText>
                  {i.badge}
                  <span className="w-5 shrink-0">
                    <Select.ItemIndicator>{tick}</Select.ItemIndicator>
                  </span>
                </Select.Item>
              ))}
            </Select.List>
          </Select.Popup>
        </Select.Positioner>
      </Select.Portal>
    </Select.Root>
  );
}

function SearchList(props: Props) {
  const { id, label, items, value, onChange, disabled, className, children } = props;
  const picked = items.find((i) => i.value === value) ?? null;
  return (
    <Combobox.Root items={items} value={picked} onValueChange={(i) => i && i.value !== value && onChange(i.value)} isItemEqualToValue={(a, b) => a.value === b.value} autoHighlight disabled={disabled}>
      <Combobox.Trigger id={id} aria-label={label} className={cn(look.trigger, className)}>
        {children ?? labelOf(props)}
        {arrow}
      </Combobox.Trigger>
      <Combobox.Portal>
        <Combobox.Positioner sideOffset={4} className="z-50">
          <Combobox.Popup aria-label={label} className={look.popup}>
            <Combobox.Input aria-label={"Search " + label} placeholder="Search" className="edge mb-1.5 h-11 w-full shrink-0 bg-ground px-3 text-base placeholder:text-muted" />
            <Combobox.Empty className="px-3 py-3 text-sm text-muted empty:hidden">Nothing found.</Combobox.Empty>
            <Combobox.List className={look.list}>
              {(i: DropdownItem) => (
                <Combobox.Item key={i.value} value={i} className={itemClass(i)}>
                  {slot(i)}
                  <span className="min-w-0 flex-1">{i.label}</span>
                  {i.badge}
                  <span className="w-5 shrink-0">
                    <Combobox.ItemIndicator>{tick}</Combobox.ItemIndicator>
                  </span>
                </Combobox.Item>
              )}
            </Combobox.List>
          </Combobox.Popup>
        </Combobox.Positioner>
      </Combobox.Portal>
    </Combobox.Root>
  );
}
