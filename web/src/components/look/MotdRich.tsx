import BoldMark from "@tiptap/extension-bold";
import Document from "@tiptap/extension-document";
import ItalicMark from "@tiptap/extension-italic";
import Paragraph from "@tiptap/extension-paragraph";
import Strike from "@tiptap/extension-strike";
import Text from "@tiptap/extension-text";
import { Color, TextStyle } from "@tiptap/extension-text-style";
import UnderlineMark from "@tiptap/extension-underline";
import { UndoRedo } from "@tiptap/extensions";
import { Mark, mergeAttributes, Node } from "@tiptap/core";
import { EditorContent, useEditor, useEditorState, type Editor } from "@tiptap/react";
import { Bold, Italic, Strikethrough, Underline } from "lucide-react";
import { useEffect } from "react";

import { docToMotd, MAX_LINES, motdToDoc, type DocNode } from "@/lib/motdDoc";
import { cn } from "@/lib/cn";
import { motdColors } from "@/lib/motdText";

const Obfuscated = Mark.create({
  name: "obfuscated",
  parseHTML: () => [{ tag: "span[data-obfuscated]" }],
  renderHTML: ({ HTMLAttributes }) => ["span", mergeAttributes(HTMLAttributes, { "data-obfuscated": "", class: "underline decoration-dotted" }), 0],
});

// {name} as one piece: it is removed whole, never half
const Variable = Node.create({
  name: "variable",
  group: "inline",
  inline: true,
  atom: true,
  addAttributes: () => ({ name: { default: "" } }),
  parseHTML: () => [{ tag: "span[data-variable]" }],
  renderHTML: ({ node, HTMLAttributes }) => ["span", mergeAttributes(HTMLAttributes, { "data-variable": node.attrs.name, class: "edge mx-px bg-line px-1" }), "{" + node.attrs.name + "}"],
});

const TwoLines = Document.extend({ content: `paragraph{1,${MAX_LINES}}` });
const swatch = "edge size-9 aria-pressed:outline-3 aria-pressed:outline-offset-[-3px] aria-pressed:outline-sky";
const tool = "edge flex size-9 items-center justify-center bg-raised hover:bg-line";

function Toolbar({ editor }: { editor: Editor }) {
  const color = useEditorState({ editor, selector: ({ editor: e }) => e.getAttributes("textStyle").color as string | undefined });
  const run = (f: (c: ReturnType<Editor["chain"]>) => ReturnType<Editor["chain"]>) => f(editor.chain().focus()).run();
  return (
    <div className="flex flex-wrap gap-1">
      {motdColors.map((c) => (
        <button key={c} type="button" aria-label={`Colour ${c}`} aria-pressed={c === color} onMouseDown={(e) => e.preventDefault()} onClick={() => run((x) => x.setColor(c))} style={{ background: c }} className={swatch} />
      ))}
      <label className={cn(tool, "cursor-pointer", color && !motdColors.includes(color) && "outline-3 outline-offset-[-3px] outline-sky")}>
        <span className="sr-only">Hex colour</span>
        <input type="color" aria-label="Hex colour" value={color ?? "#ff8800"} onChange={(e) => run((x) => x.setColor(e.target.value))} className="size-6 cursor-pointer bg-transparent" />
      </label>
      {[
        ["Bold", Bold, (x: ReturnType<Editor["chain"]>) => x.toggleBold()],
        ["Italic", Italic, (x: ReturnType<Editor["chain"]>) => x.toggleItalic()],
        ["Underline", Underline, (x: ReturnType<Editor["chain"]>) => x.toggleUnderline()],
        ["Strikethrough", Strikethrough, (x: ReturnType<Editor["chain"]>) => x.toggleStrike()],
      ].map(([label, Icon, f]) => {
        const I = Icon as typeof Bold;
        return (
          <button key={label as string} type="button" aria-label={label as string} onMouseDown={(e) => e.preventDefault()} onClick={() => run(f as never)} className={tool}>
            <I className="size-4" />
          </button>
        );
      })}
      <button type="button" aria-label="Obfuscated" onMouseDown={(e) => e.preventDefault()} onClick={() => run((x) => x.toggleMark("obfuscated"))} className={tool + " text-xs font-bold"}>?#</button>
      <button type="button" onMouseDown={(e) => e.preventDefault()} onClick={() => run((x) => x.unsetColor().unsetAllMarks())} className="edge h-9 bg-raised px-2 text-sm font-bold hover:bg-line">Clear</button>
    </div>
  );
}

// the rich view: colours and formats shown in the text, no codes; change = the new code text
export default function MotdRich({ value, insert, onChange }: { value: string; insert: { name: string; n: number } | null; onChange: (codes: string) => void }) {
  const editor = useEditor({
    extensions: [
      Paragraph,
      Text,
      BoldMark,
      ItalicMark,
      UnderlineMark,
      Strike,
      UndoRedo,
      TwoLines,
      TextStyle,
      Color,
      Obfuscated,
      Variable,
    ],
    content: motdToDoc(value),
    onUpdate: ({ editor: e }) => onChange(docToMotd(e.getJSON() as DocNode)),
    editorProps: { attributes: { "aria-label": "MOTD", class: "edge min-h-20 bg-[#111] p-3 font-mono text-base leading-6 text-[#fff] focus-visible:outline-sky [&_p]:min-h-6 [&_.ProseMirror-selectednode]:outline-3 [&_.ProseMirror-selectednode]:outline-sky [&_*::selection]:bg-sky/40 [&_*::selection]:text-inherit" } },
  });
  useEffect(() => {
    if (!insert || !editor) return;
    // takes the style of the text it lands in, typed text does the same
    const { selection, storedMarks } = editor.state;
    const marks = (selection.empty && storedMarks) || selection.$to.marks();
    editor.chain().focus().insertContent({ type: "variable", attrs: { name: insert.name }, marks: marks.map((m) => m.toJSON()) }).run();
  }, [insert, editor]);
  if (!editor) return null;
  return (
    <div className="flex flex-col gap-3">
      <Toolbar editor={editor} />
      <EditorContent editor={editor} />
    </div>
  );
}
