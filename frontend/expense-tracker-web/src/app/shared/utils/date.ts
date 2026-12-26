// Formats a Date as "yyyy-MM-dd" using the user's LOCAL calendar day.
// toISOString() would use UTC and can give yesterday's date for users east of UTC (e.g. India after midnight).
export function toLocalDateString(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}
