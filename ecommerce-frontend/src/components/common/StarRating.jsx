import { Star } from 'lucide-react';

export default function StarRating({ rating = 0, count, size = 'sm' }) {
  const iconClass = size === 'lg' ? 'w-5 h-5' : 'w-4 h-4';
  const rounded = Math.round(Number(rating || 0));

  return (
    <div className="flex items-center gap-1.5">
      <div className="flex items-center gap-0.5">
        {[1, 2, 3, 4, 5].map((star) => (
          <Star
            key={star}
            className={`${iconClass} ${
              star <= rounded ? 'text-amber-400 fill-amber-400' : 'text-slate-200 fill-slate-200'
            }`}
          />
        ))}
      </div>
      {count !== undefined && (
        <span className="text-xs text-slate-500 font-medium">
          {Number(rating || 0).toFixed(1)} ({count})
        </span>
      )}
    </div>
  );
}
