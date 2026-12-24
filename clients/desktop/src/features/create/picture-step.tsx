import { memo, useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { Notice } from "@/components/ui/notice";
import { Tip } from "@/components/ui/tip";
import type { SlideSummary } from "@/daemon/contract";
import type { Words } from "@/i18n/en";
import { EXTENSIONS } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";
import { lostFallbacks } from "./checks";
import { CropList } from "./crop-editor";
import { isDefault } from "./crops";
import {
  type Book,
  columnsOf,
  DEFAULT_CROPS,
  type ImageRule,
  isSet,
  lacksAll,
  newImageRule,
  shapeNames,
  slideOf,
  usable,
} from "./draft";
import { useDraft, useEntries } from "./draft-context";
import { PathField } from "./path-field";
import { ColumnsInput, focusNext, GoneRule, RuleIntro } from "./rule-parts";
import { useSlidePreview } from "./slide-previews";
import { ShapeList, SlideStage } from "./slide-stage";

/** What the head of the step says while it is closed. */
export const pictureSummary = (book: Book, words: Words): string =>
  words.rules.picture.summary(usable(book) ? book.images.filter((rule) => !rule.gone && isSet(rule)).length : 0);

type EditImages = (edit: (images: ImageRule[]) => ImageRule[]) => void;

type EditorProps = {
  shape: string;
  rule: ImageRule | undefined;
  /** The width of the shape over its height. */
  ratio: number;
  suggestions: string[];
  edit: EditImages;
};

/** The rule of the chosen shape. Apart from the slide, so that pointing at shapes does not draw it again. */
const RuleEditor = memo(function RuleEditor({ shape, rule, ratio, suggestions, edit }: EditorProps) {
  const words = useWords().rules.picture;
  const crop = useWords().rules.crop;
  const { files } = useServices();
  const { columns, crops, fallback } = rule ?? newImageRule(shape);
  /** Changes the rule, which is made with the first change. */
  const change = (patch: (rule: ImageRule) => Partial<ImageRule>) =>
    edit((images) => {
      const own = (other: ImageRule) => !other.gone && other.shape === shape;
      return images.some(own)
        ? images.map((other) => (own(other) ? { ...other, ...patch(other) } : other))
        : [...images, { ...newImageRule(shape), ...patch(newImageRule(shape)) }];
    });
  const row = useRef<HTMLDivElement>(null);
  const pick = async () => {
    const [path] = await files.pick({ title: words.choose, kind: words.fallbackKind, extensions: EXTENSIONS.image });
    if (path) change(() => ({ fallback: path }));
  };
  return (
    <>
      <h4 className="kit-subject" title={shape}>
        {shape}
      </h4>
      <div className="kit-sechead">
        <strong className="kit-sec">{words.source}</strong>
        <Button
          className="sg-btn--sm kit-destroy"
          title={words.clearTip}
          disabled={!columns.length && !fallback}
          onClick={() => change(() => ({ columns: [], fallback: "" }))}
        >
          <Icon name="delete" size={14} />
          <span>{words.clearAll}</span>
        </Button>
      </div>
      <RuleIntro />
      <div className="kit-source">
        <span className="small">{words.column}</span>
        <ColumnsInput
          target={shape}
          label={words.columnsFor(shape)}
          placeholder={words.columnsHint}
          value={columns}
          suggestions={suggestions}
          onChange={(next) => change(() => ({ columns: next }))}
        />
        <span className="small">
          {words.fallback}
          <Tip text={words.fallbackTip} />
        </span>
        <div className="kit-pathrow" ref={row}>
          <PathField
            kind="image"
            optional
            placeholder={words.notChosen}
            label={words.fallbackPath(shape)}
            path={fallback}
            onSettle={(path) => change(() => ({ fallback: path }))}
          >
            <Button className="sg-btn--sm kit-write" onClick={() => void pick()}>
              <Icon name="image" size={14} />
              <span>{words.choose}</span>
            </Button>
            {fallback ? (
              <Button
                className="sg-btn--sm kit-destroy"
                aria-label={words.removeFallback}
                title={words.removeFallback}
                onClick={() => {
                  row.current?.querySelector("input")?.focus();
                  change(() => ({ fallback: "" }));
                }}
              >
                <Icon name="delete" size={16} />
              </Button>
            ) : null}
          </PathField>
        </div>
      </div>
      {/* With no column and no replacement picture nothing is put in the shape, so there is nothing to crop. */}
      {columns.length || fallback ? (
        <>
          <div className="kit-sechead">
            <strong className="kit-sec">{crop.title}</strong>
            <Button
              className="sg-btn--sm"
              title={crop.resetTip}
              disabled={isDefault(crops)}
              onClick={() => change(() => ({ crops: DEFAULT_CROPS }))}
            >
              <Icon name="arrow-reset" size={14} />
              <span>{crop.reset}</span>
            </Button>
          </div>
          <p className="small muted">{crop.intro}</p>
          <CropList crops={crops} ratio={ratio} onChange={(next) => change((now) => ({ crops: next(now.crops) }))} />
        </>
      ) : null}
    </>
  );
});

function PictureRules({ book, slide }: { book: Book; slide: SlideSummary }) {
  const all = useWords();
  const words = all.rules.picture;
  const draft = useDraft();
  const entries = useEntries(book.id);
  const template = book.template as NonNullable<Book["template"]>;
  const [picture] = useSlidePreview({ path: template.path, modified: template.file?.modified ?? null }, template.slide);
  const [picked, setPicked] = useState<string | null>(null);
  const [over, setOver] = useState<string | null>(null);
  const latest = useRef(book.id);
  latest.current = book.id;
  const [edit] = useState<EditImages>(
    () => (change: (images: ImageRule[]) => ImageRule[]) =>
      draft.changeBook(latest.current, (now) => ({ ...now, images: change(now.images) })),
  );
  const root = useRef<HTMLDivElement>(null);

  const names = shapeNames(slide.shapes);
  const shape = slide.shapes.find((other) => other.name === picked);
  const live = book.images.filter((rule) => !rule.gone);
  const gone = book.images.filter((rule) => rule.gone);
  const short = live.filter((rule) => lacksAll(book, rule));
  const bad = new Set(short.map((rule) => rule.shape));
  const ruled = new Set(live.filter(isSet).map((rule) => rule.shape));
  const free = names.filter((name) => !ruled.has(name));
  const lost = lostFallbacks(book, entries);

  const goneList = gone.length ? (
    <div className="kit-imgstep__lost" data-issue="warn">
      {gone.map((rule) => {
        const isThis = (other: ImageRule) => !!other.gone && other.shape === rule.shape;
        const leave = (notice: Element | null) => focusNext(root.current, notice, ".sg-notice", ".kit-chips button");
        return (
          <Notice key={rule.shape} tone="warn">
            {words.gone.before}
            <span className="mono">{rule.shape}</span>
            {words.gone.after}
            <GoneRule
              name={rule.shape}
              columns={rule.columns}
              targets={free}
              what="shape"
              onRemove={() => {
                leave(document.activeElement?.closest(".sg-notice") ?? null);
                edit((images) => images.filter((other) => !isThis(other)));
              }}
              onMove={(to) => {
                const chips = [...(root.current?.querySelectorAll<HTMLElement>(".sg-chip") ?? [])];
                chips.find((other) => other.title === to)?.focus();
                setPicked(to);
                edit((images) =>
                  images
                    .filter((other) => isThis(other) || other.gone || other.shape !== to)
                    .map((other) => {
                      if (!isThis(other)) return other;
                      const { gone: _, ...moved } = other;
                      return { ...moved, shape: to };
                    }),
                );
              }}
            />
          </Notice>
        );
      })}
    </div>
  ) : null;

  if (!names.length) {
    return (
      <div ref={root}>
        {goneList}
        <p className="small muted">{all.rules.shapes.none}</p>
      </div>
    );
  }
  const marks = { hot: picked, setHot: setPicked, over, setOver, ruled };
  return (
    <div className="kit-imgstep" ref={root}>
      <div className="kit-imgstep__canvas">
        <SlideStage {...marks} slide={slide} picture={picture} label={all.rules.shapes.slide} />
      </div>
      <div className="kit-peek__side kit-imgstep__shapes">
        <section>
          <ShapeList {...marks} slide={slide} bad={bad} />
        </section>
      </div>
      {lost.length ? (
        <div className="kit-imgstep__lost" data-issue="warn">
          {lost.map((rule) => (
            <Notice key={rule.shape} tone="warn">
              {words.lost.before}
              <span className="mono">{rule.shape}</span>
              {words.lost.after}
            </Notice>
          ))}
        </div>
      ) : null}
      {goneList}
      {short.length ? (
        <div className="kit-imgstep__lost" data-issue="warn">
          {short.map((rule) => (
            <Notice key={rule.shape} tone="warn">
              <span className="mono">{rule.shape}</span>
              {words.lacking(all.rules.columns.noneHasColumn, !!rule.fallback)}
            </Notice>
          ))}
        </div>
      ) : null}
      <div className="kit-imgstep__rule">
        {shape ? (
          <RuleEditor
            key={shape.name}
            shape={shape.name}
            rule={live.find((rule) => rule.shape === shape.name)}
            ratio={shape.width / shape.height}
            suggestions={columnsOf(book.sheets)}
            edit={edit}
          />
        ) : (
          <p className="kit-pickhint">
            <Icon name="arrow-up" size={18} />
            <span>{words.pickHint}</span>
          </p>
        )}
      </div>
    </div>
  );
}

export function PictureStep({ book }: { book: Book }) {
  const words = useWords().rules.picture;
  const slide = usable(book) ? slideOf(book) : undefined;
  if (slide) return <PictureRules book={book} slide={slide} />;
  return (
    <p className="small muted">
      {words.chooseTemplate.before}
      <strong>{words.chooseTemplate.step}</strong>
      {words.chooseTemplate.after}
    </p>
  );
}
