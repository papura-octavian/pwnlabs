import { SessionAi, SessionModel } from '../core/api/session.model';
import { aiProblem } from './ai-problem';

const model = (name: string, rooms: string[], neededMb: number | null = 6900, isHere = true): SessionModel => ({ name, rooms, neededMb, isHere });
const ai = (models: SessionModel[], change: Partial<SessionAi> = {}): SessionAi =>
  ({ hasOllama: true, models, neededMb: models.reduce((sum, m) => sum + (m.neededMb ?? 0), 0), cardMb: 8192, ...change });

describe('aiProblem', () => {
  it('is quiet when the models fit, or nobody knows the card', () => {
    expect(aiProblem(null)).toBeNull();
    expect(aiProblem(ai([model('q:9b', ['Seven Locks'])]))).toBeNull();
    expect(aiProblem(ai([model('q:27b', ['Seven Locks'], 19_000)], { cardMb: null }))).toBeNull();
  });

  it('names the rooms and the models that do not fit together', () => {
    const problem = aiProblem(ai([model('q:9b', ['Chatty Concierge']), model('q:4b', ['Seven Locks'], 3600)]))!;
    expect(problem.title).toBe('Two AI models do not fit together');
    expect(problem.text).toBe('Chatty Concierge uses q:9b and Seven Locks uses q:4b. They need about 10.3 GB and the graphics card has 8 GB, so they take turns and students wait longer.');
    expect(aiProblem(ai([model('q:9b', ['A', 'B', 'C']), model('q:4b', [])]))!.text).toContain('3 rooms use q:9b and another class uses q:4b.');
  });

  it('says that one large model is slow', () => {
    expect(aiProblem(ai([model('q:27b', ['Seven Locks'], 19_456)]))).toEqual({
      title: 'q:27b is too large for the graphics card', text: 'It needs about 19 GB and the card has 8 GB. It works, but it answers slowly.', inRooms: true,
    });
  });

  it('knows the key of the teacher and the other computer', () => {
    const key = { works: false, models: ['small'], rooms: ['Seven Locks'], answersEach: 100 };
    expect(aiProblem(ai([], { key }))!.text).toBe('Seven Locks answers through it. Put it in again on the page AI for your rooms.');
    expect(aiProblem(ai([], { key: { ...key, works: true } }))).toBeNull();
    const elsewhere = { isElsewhere: true, cardMb: null };
    expect(aiProblem(ai([model('q:9b', ['Seven Locks'], 0, false)], elsewhere))!.text).toContain('The computer that runs the models does not have it.');
    expect(aiProblem(ai([model('q:9b', ['Seven Locks'])], { ...elsewhere, hasOllama: false }))!.title).toBe('The computer with the AI models does not answer');
  });

  it('puts what stops a room before what slows it down', () => {
    const models = [model('q:9b', ['Seven Locks'], 6900, false), model('q:27b', [], 19_000, false)];
    expect(aiProblem(ai(models))!.text).toBe('Seven Locks uses q:9b. Download it in Rooms, under More.');
    expect(aiProblem(ai(models, { hasOllama: false }))!.text).toBe('It runs the AI models, and Seven Locks cannot be solved without it.');
  });
});
