// Measures the search in documents through the real API: is the right place first, or at least among the first three?
// Start the database, a model (eng/ollama.ps1 serve), the API and the worker (process-documents), both with Ai__Endpoint and Ai__EmbeddingModel. Then:
//   OPSMIND_EMAIL=... OPSMIND_PASSWORD=... node eng/search-eval.mjs [origin] [--words-only]
// --words-only compares with the search without a model: start the API without the two settings.
// The limit of 30 searches per minute makes it wait. RateLimit__SearchesPerMinute=1000 for the API avoids that.
import { signIn } from './eval-client.mjs';

const wordsOnly = process.argv.includes('--words-only');
const origin = process.argv.slice(2).find((argument) => !argument.startsWith('--')) ?? 'http://127.0.0.1:5080';
const samples = new URL('../docs/samples/', import.meta.url);

// Question, start of the document name, start of the heading. The gecelik-rapor-isi.txt log has no headings.
const sameLanguage = [
  ['Bağlantılar neden bitti?', 'veritabani', 'Belirtiler'],
  ['Oturumları tek tek kapatayım mı?', 'veritabani', 'İlk kontrol'],
  ['Eski sürüme dönmeye kim karar verir?', 'veritabani', 'Geri alma'],
  ['Havuzu büyütsek sorun çözülür mü?', 'veritabani', 'Havuz boyutu'],
  ['VPN açılır açılmaz düşüyor', 'vpn', 'Bağlantı hemen kopuyor'],
  ['Şifremi çok kez yanlış girdim, giremiyorum', 'vpn', 'Hesap kilitlendi'],
  ['Tünel açık fakat intranet açılmıyor', 'vpn', 'Bağlı ama'],
  ['Kaç müşteri işlendi gece işinde?', 'gecelik', ''],
  ['How do I know whether the payment provider is at fault?', 'payment', 'Is the gateway'],
  ['What do we do with payments while the provider is down?', 'payment', 'The gateway is degraded'],
  ['How fast may we empty the queue?', 'payment', 'After the recovery'],
  ['Why do partners get TLS errors suddenly?', 'certificate', 'The job was disabled'],
  ['When do certificates get renewed?', 'certificate', 'Automatic renewal'],
];
const crossLanguage = [
  ['Ödeme sağlayıcısı çökerse ödemeleri ne yapacağız?', 'payment', 'The gateway is degraded'],
  ['Sertifikanın süresi neden doldu?', 'certificate', 'The job was disabled'],
  ['Kuyruğu ne hızla boşaltabiliriz?', 'payment', 'After the recovery'],
  ['İş ortaklarına kim haber verir?', 'certificate', 'Who is informed'],
  ['Who decides about a rollback?', 'veritabani', 'Geri alma'],
  ['My account is locked after wrong passwords', 'vpn', 'Hesap kilitlendi'],
  ['Does a bigger connection pool fix a leak?', 'veritabani', 'Havuz boyutu'],
  ['VPN is connected but internal sites do not open', 'vpn', 'Bağlı ama'],
];
const unrelated = [
  'Yarın hava nasıl olacak?',
  'Who won the football match?',
  'Makarna nasıl yapılır?',
  'Which guitar should a beginner buy?',
  'En yakın eczane nerede?',
  'How tall is Mount Everest?',
];

const { call, upload } = await signIn(origin);
const others = await upload([samples], { meaning: !wordsOnly });
if (others.length) console.log(`Note: the tenant has ${others.length} other documents, which compete with the samples.`);

let milliseconds = 0;
async function search(query) {
  const answer = await call('POST', '/api/v1/search', JSON.stringify({ query }));
  milliseconds = answer.milliseconds;
  return answer.json;
}

if (wordsOnly && (await search('test')).meaningSearched) throw new Error('The API has a model. Start it without Ai__EmbeddingModel for --words-only.');

const times = [];
async function ask(question) {
  const answer = await search(question);
  times.push(milliseconds);
  if (answer.meaningSearched === wordsOnly) throw new Error(`The model stopped answering at: ${question}`);
  return answer.results;
}

const placeOf = ({ documentName, place }) => `${documentName} ${place.heading ?? `lines ${place.fromLine}-${place.toLine}`}`;
for (const [title, questions] of [['Same language', sameLanguage], ['Other language', crossLanguage]]) {
  let first = 0;
  let firstThree = 0;
  for (const [question, document, heading] of questions) {
    const results = await ask(question);
    const position = results.findIndex((hit) => hit.documentName.startsWith(document) && (hit.place.heading ?? '').startsWith(heading));
    first += position === 0;
    firstThree += position >= 0 && position < 3;
    if (position !== 0) console.log(`  not first: ${question} -> ${position < 0 ? 'not found' : `place ${position + 1}`}, first is ${results[0] ? placeOf(results[0]) : 'nothing'}`);
  }
  console.log(`${title}: right place first ${first} of ${questions.length}, in the first three ${firstThree} of ${questions.length}.`);
}

let silent = 0;
for (const question of unrelated) {
  const results = await ask(question);
  silent += results.length === 0;
  if (results.length) console.log(`  unrelated: ${question} -> ${results.length} results, first is ${placeOf(results[0])} by ${results[0].matchedBy.join(' and ')}`);
}
console.log(`Unrelated questions without a result: ${silent} of ${unrelated.length}.`);
times.sort((a, b) => a - b);
console.log(`Milliseconds per search${wordsOnly ? ' by words only' : ''}: median ${times[times.length >> 1].toFixed(0)}, slowest ${times.at(-1).toFixed(0)}.`);
