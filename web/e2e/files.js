/**
 * A file for setInputFiles. JavaScript, because the types of Node are not installed.
 * @param {string} name
 * @param {string} text
 */
export const textFile = (name, text) => ({ name, mimeType: 'text/plain', buffer: Buffer.from(text) });
