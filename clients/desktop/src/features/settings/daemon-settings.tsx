import { PathRow } from "@/components/ui/path-row";
import { SettingRow } from "@/components/ui/setting-row";
import { Switch } from "@/components/ui/switch";
import { useMirror, useServices, useWords } from "@/services/services";
import { DaemonLog } from "./daemon-log";
import { type Form, Marked, NumberSetting, PasswordSetting, TextSetting } from "./fields";

const KB = 1024;
const MB = 1024 * KB;

export function Network({ form }: { form: Form }) {
  const text = useWords().settings;
  const useProxy = "network.proxy.useProxy";
  const proxy = Boolean(form.values[useProxy]);
  return (
    <div className="kit-set__grid">
      <SubHead id="retry" title={text.retry} />
      <div className="kit-span2 kit-set__row3">
        <NumberSetting form={form} name="network.retry.maxRetries" label={text.retries} hint={text.retriesNote} />
        <NumberSetting form={form} name="network.retry.timeout" label={text.timeout} hint={text.timeoutNote} min={1} />
        <NumberSetting
          form={form}
          name="network.retry.maxRetryDelay"
          label={text.retryDelay}
          hint={text.retryDelayNote}
        />
      </div>
      <div className="kit-set__rule" />
      <SubHead id="download" title={text.download} />
      <NumberSetting
        form={form}
        name="network.maxDownloadBytes"
        label={text.maxSize}
        hint={text.maxSizeNote}
        unit={MB}
      />
      <NumberSetting
        form={form}
        name="network.maxBytesPerSecond"
        label={text.maxSpeed}
        hint={text.maxSpeedNote}
        unit={KB}
      />
      <div className="kit-set__rule" />
      <SubHead id="proxy" title={text.proxy} />
      <div className="kit-span2">
        <SettingRow
          title={<Marked dirty={useProxy in form.edits}>{text.useProxy}</Marked>}
          description={text.useProxyNote}
          onToggle={() => form.set(useProxy, !proxy)}
          control={<Switch aria-label={text.useProxy} checked={proxy} onChange={(on) => form.set(useProxy, on)} />}
        />
      </div>
      {proxy ? (
        <>
          <p className="kit-span2 kit-set__note">{text.proxyScope}</p>
          <TextSetting
            form={form}
            name="network.proxy.proxyAddress"
            label={text.proxyAddress}
            placeholder="proxy.local:8080"
            mono
          />
          <TextSetting form={form} name="network.proxy.username" label={text.username} />
          <TextSetting form={form} name="network.proxy.domain" label={text.domain} mono />
          <PasswordSetting form={form} name="network.proxy.password" label={text.password} />
        </>
      ) : null}
    </div>
  );
}

export function Performance({ form }: { form: Form }) {
  const text = useWords().settings;
  return (
    <div className="kit-set__grid">
      <NumberSetting
        form={form}
        name="performance.maxConcurrentWorksheets"
        label={text.atOnce}
        hint={text.atOnceNote}
        min={1}
      />
    </div>
  );
}

export function Preview({ form }: { form: Form }) {
  const text = useWords().settings;
  return (
    <div className="kit-set__grid">
      <TextSetting form={form} name="preview.fallbackFont" label={text.font} hint={text.fontNote} placeholder="Arial" />
    </div>
  );
}

export function Diagnostics() {
  const text = useWords().settings;
  const { files } = useServices();
  const folder = useMirror((mirror) => mirror.info?.folder);
  return (
    <>
      <SubHead id="folders" title={text.folders} />
      <div style={{ margin: "var(--space-4) 0 var(--space-6)" }}>
        <p className="kit-set__note">{text.folderNote}</p>
        {folder ? (
          <PathRow
            value={folder}
            copyHint={text.copyPath}
            doneLabel={text.copied}
            openLabel={text.openFolder}
            onOpen={() => void files.reveal(folder).catch(() => {})}
          />
        ) : null}
      </div>
      <SubHead id="logbox" title={text.logs} />
      <div style={{ marginTop: "var(--space-4)" }}>
        <DaemonLog />
      </div>
    </>
  );
}

function SubHead({ id, title }: { id: string; title: string }) {
  return (
    <h4 data-sec={id} className="kit-set__subhead kit-span2">
      {title}
    </h4>
  );
}
