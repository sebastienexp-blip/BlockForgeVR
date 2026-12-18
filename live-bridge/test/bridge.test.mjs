import assert from 'node:assert/strict';
import { toGame, broadcastTargets } from '../bf-live.mjs';

const user = { userId: '1', uniqueId: 'lucie', nickname: 'Lucie' };
assert.deepEqual(toGame({ type: 'chat', user: { ...user }, comment: '!zombie' }), { t: 'chat', n: 'Lucie', u: 'lucie', m: '!zombie' });
// combo en cours : rien ; fin de combo : un seul message avec le total
assert.equal(toGame({ type: 'gift', user, giftName: 'Rose', repeatCount: 3, repeatEnd: false, streakable: true }), null);
assert.deepEqual(toGame({ type: 'gift', user, giftName: 'Rose', repeatCount: 5, repeatEnd: true, streakable: true, diamondCount: 1 }), { t: 'gift', n: 'Lucie', u: 'lucie', g: 'Rose', c: 5, d: 1 });
// cadeau non enchaînable : envoyé tout de suite
assert.equal(toGame({ type: 'gift', user, giftName: 'Galaxy', repeatCount: 1, repeatEnd: false, streakable: false, diamondCount: 1000 }).g, 'Galaxy');
assert.deepEqual(toGame({ type: 'member', user }), { t: 'join', n: 'Lucie', u: 'lucie' });
assert.equal(toGame({ type: 'like', user, likeCount: 12 }).c, 12);
const withPhoto = toGame({ type: 'chat', user: { ...user, avatarUrl: 'https://p16-sign-va.tiktokcdn.com/x.webp' }, comment: 'yo' });
assert.ok(withPhoto.av.startsWith('/photo?u=https%3A'));
assert.equal(toGame({ type: 'chat', user: { ...user, avatarUrl: 'https://evil.example/x.png' }, comment: 'yo' }).av, undefined);
assert.ok(broadcastTargets().includes('255.255.255.255'));
console.log('✅ tests du pont OK');
