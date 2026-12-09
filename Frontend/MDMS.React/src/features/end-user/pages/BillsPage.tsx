import { useTranslation } from 'react-i18next';
import { PageHeader } from '../../../shared/components';
import { BillsTable } from '../../../shared/components/BillsTable';
import { PaymentHistoryTable } from '../components/PaymentHistoryTable';

export default function BillsPage() {
  const { t } = useTranslation();
  return (
    <div className="space-y-6">
      <PageHeader
        title={t('pageTitles.myBills')}
        subtitle="All bills are generated on the 1st of every month."
      />
      <BillsTable />
      <PaymentHistoryTable />
    </div>
  );
}
