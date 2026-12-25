import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { Icon } from "@/components/ui/icon";
import { useServices, useWords } from "@/services/services";
import { RunFrame } from "./run-frame";

/** Every run that can go on by itself or was paused. One that failed is in Results until it is retried. */
export function ProgressScreen() {
  const words = useWords().runs.progress;
  const { navigation } = useServices();
  return (
    <RunFrame
      tab="progress"
      empty={
        <EmptyState
          icon="running"
          title={words.empty}
          action={
            <Button variant="primary" onClick={() => navigation.setState({ tab: "create" })}>
              <Icon name="add" size={16} />
              <span>{words.create}</span>
            </Button>
          }
        >
          {words.emptyText}
        </EmptyState>
      }
    />
  );
}
