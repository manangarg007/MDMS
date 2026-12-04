import { PageHeader } from '../../../shared/components';
import { BillsTable } from '../../../shared/components/BillsTable';

export default function BillsPage() {
  return (
    <div className="space-y-6">
      <PageHeader
        title="My bills"
        subtitle="All bills are generated on the 1st of every month."
      />
      <BillsTable />
    </div>
  );
}
