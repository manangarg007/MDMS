const MAX_CHART_POINTS = 200;

export function downsampleChart<T>(points: T[], value: (point: T) => number): T[] {
  if (points.length <= MAX_CHART_POINTS) return points;

  const result = [points[0]];
  const buckets = (MAX_CHART_POINTS - 2) / 2;
  const width = (points.length - 2) / buckets;
  for (let bucket = 0; bucket < buckets; bucket++) {
    const start = 1 + Math.floor(bucket * width);
    const end = 1 + Math.floor((bucket + 1) * width);
    let min = start;
    let max = start;
    for (let index = start + 1; index < end; index++) {
      if (value(points[index]) < value(points[min])) min = index;
      if (value(points[index]) > value(points[max])) max = index;
    }
    result.push(points[Math.min(min, max)]);
    if (min !== max) result.push(points[Math.max(min, max)]);
  }
  result.push(points[points.length - 1]);
  return result;
}
