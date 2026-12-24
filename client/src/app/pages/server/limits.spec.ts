import { ServerDetails } from '../../core/api/server.model';
import { limitsOf } from './limits';

const server = { studentMb: 171, desktopMb: 1300, mostLabs: 100, mostDesktops: 100 } as ServerDetails;
const auto = { labs: null, desktops: null };

describe('limitsOf', () => {
  // The same numbers as in ServerCapacityTests: the page must say what the server does.
  it('counts from the memory when nobody chose', () => {
    expect(limitsOf(server, { memoryGb: 112, ...auto })).toMatchObject({ labs: 100, desktops: 77, labsFit: 100, desktopsFit: 77, problem: '' });
    expect(limitsOf(server, { memoryGb: 13, ...auto })).toMatchObject({ labs: 77, desktops: 9 });
    expect(limitsOf(server, { memoryGb: 1, ...auto })).toMatchObject({ labs: 5, desktops: 0 });
  });

  it('says how many fit when the owner asks for more', () => {
    const limits = limitsOf(server, { memoryGb: 112, labs: 100, desktops: 90 });
    expect(limits).toMatchObject({ desktops: 90, desktopsFit: 77 });
    expect(limits.problem).toBe('90 Kali need 129 GB, but the labs may use 112 GB. 77 fit.');
    expect(limitsOf(server, { memoryGb: 13, labs: 80, desktops: 5 }).problem).toContain('80 labs need 13.4 GB');
  });

  it('has no Kali where the installation turned it off', () => {
    expect(limitsOf({ ...server, mostDesktops: 0 }, { memoryGb: 112, labs: null, desktops: 5 })).toMatchObject({ desktops: 0, problem: '' });
  });
});
