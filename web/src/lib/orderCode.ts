// Codul scurt de ridicare, afișat identic bucătăriei și studentului, ca să poată
// potrivi aceeași comandă la ghișeu. Doar pentru afișare — nu se validează nicăieri.
export function orderCode(id: string): string {
  return `#${id.slice(-4).toUpperCase()}`;
}
