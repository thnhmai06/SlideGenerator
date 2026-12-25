import { EmptyState } from "@/components/ui/empty-state";
import { useWords } from "@/services/services";
import { RunFrame } from "./run-frame";

/** A record of what was done, by how long ago. Deleting here never touches the presentations. */
export function ResultsScreen() {
  const words = useWords().runs.results;
  return (
    <RunFrame
      tab="results"
      empty={
        <EmptyState icon="result" title={words.empty}>
          {words.emptyText}
        </EmptyState>
      }
    />
  );
}
