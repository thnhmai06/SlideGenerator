import { PageHead } from "@/components/ui/page-head";
import { Skeleton } from "@/components/ui/skeleton";
import { useMirror, useWords } from "@/services/services";

export function ResultsScreen() {
  const words = useWords();
  const loading = useMirror((mirror) => mirror.runs === null);
  return (
    <div className="kit-page">
      <PageHead icon="checkmark-circle" title={words.runs.results.title} subtitle={words.runs.results.subtitle} />
      {loading ? (
        <div className="kit-runlist" aria-busy="true" role="status" aria-label={words.common.loading}>
          {[0, 1, 2].map((row) => (
            <Skeleton key={row} height={54} radius="var(--radius-panel)" />
          ))}
        </div>
      ) : null}
    </div>
  );
}
