import { useEffect, useState } from 'react';
import { Trash2, Check, XCircle, MessageSquare } from 'lucide-react';
import { adminApi } from '../../api/adminApi';
import { useToast } from '../../context/ToastContext';
import LoadingSpinner from '../../components/common/LoadingSpinner';
import StarRating from '../../components/common/StarRating';
import Pagination from '../../components/common/Pagination';
import { formatDate, getErrorMessage } from '../../utils/formatters';

export default function AdminReviewsPage() {
  const [data, setData] = useState({ items: [], page: 1, totalPages: 0 });
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [replyText, setReplyText] = useState({});
  const toast = useToast();

  const load = async () => {
    setLoading(true);
    try {
      const res = await adminApi.getReviews({ page, pageSize: 15 });
      setData(res);
    } catch (err) {
      toast.error(getErrorMessage(err, 'Failed to load reviews.'));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, [page]);

  const handleModerate = async (rev, approved) => {
    try {
      await adminApi.moderateReview(rev.id, {
        isApproved: approved,
        adminReply: replyText[rev.id] ?? rev.adminReply
      });
      toast.success('Review updated');
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  const handleDelete = async (id) => {
    try {
      await adminApi.deleteReview(id);
      toast.success('Review deleted');
      load();
    } catch (err) {
      toast.error(getErrorMessage(err));
    }
  };

  if (loading) return <LoadingSpinner label="Loading reviews..." />;

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-bold text-slate-900">Review Moderation</h1>

      <div className="space-y-4">
        {data.items.map((rev) => (
          <div key={rev.id} className="bg-white rounded-2xl border border-slate-200 p-5 shadow-sm space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div>
                <span className="font-bold text-slate-900">{rev.productName}</span>
                <span className="text-xs text-slate-500 ml-2">by {rev.userName} • {formatDate(rev.createdAt)}</span>
              </div>
              <span className={`px-2.5 py-0.5 rounded-full text-xs font-semibold ${rev.isApproved ? 'bg-emerald-50 text-emerald-700' : 'bg-rose-50 text-rose-700'}`}>
                {rev.isApproved ? 'Approved' : 'Hidden'}
              </span>
            </div>

            <StarRating rating={rev.rating} />
            <div className="font-semibold text-sm text-slate-900">{rev.title}</div>
            <p className="text-sm text-slate-600">{rev.comment}</p>

            <div className="flex flex-wrap items-center gap-3 pt-2 border-t border-slate-100">
              <input
                value={replyText[rev.id] ?? rev.adminReply ?? ''}
                onChange={(e) => setReplyText((prev) => ({ ...prev, [rev.id]: e.target.value }))}
                placeholder="Write an official admin reply..."
                className="flex-1 min-w-[200px] px-3.5 py-1.5 rounded-xl border border-slate-200 text-xs"
              />
              <button onClick={() => handleModerate(rev, true)} className="inline-flex items-center gap-1 px-3 py-1.5 rounded-lg bg-emerald-600 text-white text-xs font-semibold">
                <Check className="w-3.5 h-3.5" /> Approve &amp; Reply
              </button>
              <button onClick={() => handleModerate(rev, false)} className="inline-flex items-center gap-1 px-3 py-1.5 rounded-lg bg-amber-500 text-white text-xs font-semibold">
                <XCircle className="w-3.5 h-3.5" /> Hide
              </button>
              <button onClick={() => handleDelete(rev.id)} className="p-1.5 text-slate-400 hover:text-rose-600">
                <Trash2 className="w-4 h-4" />
              </button>
            </div>
          </div>
        ))}
      </div>

      <Pagination page={data.page} totalPages={data.totalPages} onPageChange={setPage} />
    </div>
  );
}
