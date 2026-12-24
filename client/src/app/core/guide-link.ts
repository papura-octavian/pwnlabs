// "Guide" in the bar at the top opens at the topic of the page the teacher is on.
const TOPICS: [page: RegExp, topic: string][] = [
  [/^\/groups/, 'accounts'],
  [/^\/sessions\/new/, 'class-fits'],
  [/^\/sessions\/./, 'board'],
  [/^\/(rooms|store)/, 'choose-rooms'],
  [/^\/server/, 'class-fits'],
];

export const GUIDE = '/guide';

export function guideLink(url: string): string {
  const topic = TOPICS.find(([page]) => page.test(url))?.[1];
  return topic ? `${GUIDE}/${topic}` : GUIDE;
}
