import { useStore } from "zustand";
import { ConfirmDialog } from "@/components/ui/confirm-dialog";
import { Dialog } from "@/components/ui/dialog";
import { Icon } from "@/components/ui/icon";
import { useServices, useWords } from "@/services/services";

/** Asks before the runs are paused, and stays while a restart waits for the daemon. */
export function LeaveDialog() {
  const { leaving } = useServices();
  const words = useWords();
  const text = words.desktop.leave;
  const leave = useStore(leaving.store);
  if (!leave) return null;
  if (leave.going) {
    return leave.restart ? (
      <Dialog title={text.stopping} closeLabel={words.common.close} onDismiss={() => {}}>
        <div className="sg-confirm" role="status">
          <p>{text.restarting}</p>
        </div>
      </Dialog>
    ) : null;
  }
  return (
    <ConfirmDialog
      title={leave.restart ? text.restartTitle(leave.runs) : text.title(leave.runs)}
      closeLabel={words.common.close}
      icon={<Icon name="pause" size={20} />}
      confirmLabel={leave.restart ? text.restart : text.confirm}
      cancelLabel={words.common.cancel}
      danger={false}
      onConfirm={leaving.confirm}
      onCancel={leaving.cancel}
    >
      <p>{text.kept}</p>
      <p>{text.later}</p>
    </ConfirmDialog>
  );
}
