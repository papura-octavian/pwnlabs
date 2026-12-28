import { SessionAi } from '../core/api/session.model';
import { gigabytes } from './room-memory';

export interface Problem {
  title: string;
  text: string;
  // Another model for a room would solve it.
  inRooms: boolean;
}

const MOST_NAMES = 2;

function list(names: string[]): string {
  return names.length > 1 ? `${names.slice(0, -1).join(', ')} and ${names.at(-1)}` : (names[0] ?? '');
}

const roomsOf = (rooms: string[]) => (rooms.length > MOST_NAMES ? `${rooms.length} rooms` : list(rooms));

function uses(model: { name: string; rooms: string[] }): string {
  if (!model.rooms.length) {
    return `another class uses ${model.name}`;
  }
  return `${roomsOf(model.rooms)} ${model.rooms.length > 1 ? 'use' : 'uses'} ${model.name}`;
}

const sentence = (text: string) => `${text[0].toUpperCase()}${text.slice(1)}.`;

// What can go wrong with the AI rooms of a session, the worst first. Null when nothing does.
export function aiProblem(ai: SessionAi | null | undefined): Problem | null {
  if (!ai) {
    return null;
  }
  if (ai.key && !ai.key.works) {
    return { title: 'Your API key does not work any more', text: `${sentence(`${roomsOf(ai.key.rooms)} ${ai.key.rooms.length > 1 ? 'answer' : 'answers'} through it`)} Put it in again on the page AI for your rooms.`, inRooms: false };
  }
  const rooms = ai.models.flatMap((model) => model.rooms);
  if (!ai.hasOllama && ai.isElsewhere) {
    return { title: 'The computer with the AI models does not answer', text: `${sentence(`${roomsOf(rooms)} cannot be solved without it`)} The owner of the server looks after it.`, inRooms: false };
  }
  if (!ai.hasOllama) {
    return { title: 'Ollama does not answer', text: `It runs the AI models, and ${roomsOf(rooms)} cannot be solved without it.`, inRooms: false };
  }
  const missing = ai.models.filter((model) => !model.isHere && model.rooms.length);
  if (missing.length) {
    if (ai.isElsewhere) {
      return { title: 'An AI model is missing', text: `${sentence(list(missing.map(uses)))} The computer that runs the models does not have it. Choose another one in Rooms.`, inRooms: true };
    }
    return { title: 'An AI model is not on the server', text: `${sentence(list(missing.map(uses)))} Download it in Rooms, under More.`, inRooms: true };
  }
  if (ai.cardMb === null || ai.neededMb <= ai.cardMb) {
    return null;
  }
  const [needed, card] = [gigabytes(ai.neededMb), gigabytes(ai.cardMb)];
  if (ai.models.length === 1) {
    return {
      title: `${ai.models[0].name} is too large for the graphics card`,
      text: `It needs about ${needed} and the card has ${card}. It works, but it answers slowly.`,
      inRooms: true,
    };
  }
  return {
    title: `${ai.models.length === 2 ? 'Two' : ai.models.length} AI models do not fit together`,
    text: `${sentence(list(ai.models.map(uses)))} They need about ${needed} and the graphics card has ${card}, so they take turns and students wait longer.`,
    inRooms: true,
  };
}
