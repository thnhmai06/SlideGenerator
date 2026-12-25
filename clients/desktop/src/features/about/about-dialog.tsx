import type { ComponentProps } from "react";
import { Avatar } from "@/components/ui/avatar";
import { Button } from "@/components/ui/button";
import { Dialog } from "@/components/ui/dialog";
import { Icon } from "@/components/ui/icon";
import { LogoAnimation } from "@/components/ui/logo-animation";
import { PathRow } from "@/components/ui/path-row";
import { formatDayOfRelease } from "@/lib/format";
import { useMirror, useServices, useWords } from "@/services/services";
import { UpdateCard } from "./update-card";

const NAME = "SlideFiller";
const REPOSITORY = "https://github.com/thnhmai06/SlideGenerator";
const SPONSOR = "https://github.com/sponsors/thnhmai06";
const AUTHOR = { name: "Mai Thành", login: "thnhmai06" };
const CREDITS = [
  { role: "creator", people: [AUTHOR] },
  { role: "designer", people: [AUTHOR, { name: "Nguyễn Hoàng Văn", login: "NAV-adsf23fd" }] },
  { role: "developer", people: [AUTHOR, { name: "Hải Nguyễn", login: "Hair-Nguyeenx" }] },
] as const;
type Person = (typeof CREDITS)[number]["people"][number];

const profile = (login: string) => `https://github.com/${login}`;
const initials = (name: string) =>
  name
    .split(" ")
    .map((word) => word[0])
    .slice(-2)
    .join("")
    .toUpperCase();

export function AboutDialog({ onDismiss }: { onDismiss: () => void }) {
  const words = useWords();
  const text = words.about;
  const { files, shell, machine } = useServices();
  const info = useMirror((mirror) => mirror.info);
  const report = new URLSearchParams({ body: text.bugReport(info?.version ?? "", machine.os) });
  return (
    <Dialog
      title={words.shell.about}
      closeLabel={words.common.close}
      variant="about"
      onDismiss={onDismiss}
      bar={
        <Button variant="primary" onClick={onDismiss}>
          {words.common.close}
        </Button>
      }
    >
      <div className="kit-about">
        <div className="kit-about__brand">
          <LogoAnimation interactive delay={0} width={300} alt={NAME} />
        </div>
        <div className="kit-about__desc">
          <h3 className="kit-about__name">{NAME}</h3>
          <span className="small muted" style={{ maxWidth: 460 }}>
            {text.tagline}
          </span>
          <span className="kit-author small muted">
            {text.creator}:{" "}
            <Avatar
              src={`${profile(AUTHOR.login)}.png`}
              initials={initials(AUTHOR.name)}
              size={18}
              className="kit-author__av"
              aria-hidden
            />{" "}
            <Page className="kit-author__a" address={profile(AUTHOR.login)}>
              {AUTHOR.name}
            </Page>
          </span>
          <div className="kit-links">
            <Page address={SPONSOR}>{text.support}</Page>
            <Page address={`${REPOSITORY}/issues/new?${report}`}>{text.bug}</Page>
            <Page address={REPOSITORY}>{text.source}</Page>
            <Page address={`${REPOSITORY}/blob/main/LICENSE`}>{text.licence}</Page>
          </div>
        </div>

        <div className="kit-about__sec">
          <span className="kit-about__lbl">{text.version}</span>
          {info ? (
            <span className="kit-verline">
              <b>{text.current}:</b> {info.version} · {formatDayOfRelease(info.releasedAt)}
            </span>
          ) : null}
          <UpdateCard />
          {info &&
            (
              [
                [text.folder, info.folder],
                [text.log, info.logPath],
              ] as const
            ).map(([label, path]) => (
              <div key={label}>
                <span className="small muted">{label}</span>
                <PathRow
                  value={path}
                  copyHint={words.settings.copyPath}
                  doneLabel={words.settings.copied}
                  openLabel={text.show}
                  onOpen={() => void files.reveal(path).catch(() => {})}
                />
              </div>
            ))}
        </div>

        <div className="kit-about__sec">
          <span className="kit-about__lbl">{text.supportTitle}</span>
          <div className="kit-sup">
            <span className="kit-sup__text">
              {text.supportText.map((paragraph) => (
                <p key={paragraph}>
                  {paragraph.split(NAME).flatMap((part, index) =>
                    // biome-ignore lint/suspicious/noArrayIndexKey: the parts of one sentence never move
                    index ? [<b key={index}>{NAME}</b>, part] : [part],
                  )}
                </p>
              ))}
              <span className="kit-sup__sig">- {text.signature} -</span>
              <span className="kit-sup__hint">{text.supportHint}</span>
            </span>
            <button
              type="button"
              className="kit-heart"
              aria-label={text.heart}
              title={text.heart}
              onClick={() => void shell.openPage(SPONSOR)}
            >
              <Icon name="heart-filled" size={130} />
            </button>
          </div>
        </div>

        <div className="kit-about__sec">
          <span className="kit-about__lbl">{text.credits}</span>
          {CREDITS.map(({ role, people }) => (
            <div key={role} className="kit-credit">
              <span className="kit-credit__role">{text.roles[role]}</span>
              <span className="kit-credit__people">
                {people.map((person: Person) => (
                  <Page key={person.login} className="kit-person" address={profile(person.login)}>
                    <Avatar
                      src={`${profile(person.login)}.png`}
                      initials={initials(person.name)}
                      size={36}
                      aria-hidden
                    />
                    <span className="kit-person__t">
                      <span className="kit-person__n">{person.name}</span>
                      <span className="kit-person__u">@{person.login}</span>
                    </span>
                  </Page>
                ))}
              </span>
            </div>
          ))}
        </div>

        <div className="kit-about__foot">
          © {new Date().getFullYear()} {AUTHOR.name}
        </div>
      </div>
    </Dialog>
  );
}

/** A link that opens in the browser of the user; the web view must not leave the app. */
function Page({ address, children, ...rest }: ComponentProps<"a"> & { address: string }) {
  const { shell } = useServices();
  return (
    <a
      href={address}
      title={address}
      onClick={(event) => {
        event.preventDefault();
        void shell.openPage(address);
      }}
      {...rest}
    >
      {children}
    </a>
  );
}
