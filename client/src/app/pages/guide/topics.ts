export interface Topic {
  slug: string;
  title: string;
  // What the list says about it.
  text: string;
  // The first thing on its page.
  lead: string;
  parts: Part[];
  link?: { text: string; path: string };
}

export interface Part {
  title: string;
  text?: string;
  steps?: string[];
}

export interface TopicGroup {
  name: string;
  topics: Topic[];
}

export const GUIDE_TOPICS: TopicGroup[] = [
  {
    name: 'Before the lesson',
    topics: [
      {
        slug: 'choose-rooms', title: 'Choose rooms',
        text: 'Look at the level, the memory and what students need, then install rooms from the store.',
        lead: 'A room is one thing to break into: a website, a file, a locked program. Every student gets a private copy of it, with flags of their own.',
        parts: [
          { title: 'Find one', text: 'Type words in the line at the top of the store, for example "web easy". Press a word to add it, press it again to leave those rooms out.' },
          { title: 'See what it asks for', text: 'The page of a room says how hard it is, whether a browser is enough or it is best done in Kali, and how many of your students fit on the server.' },
          { title: 'Try it yourself first', text: 'Open the room from Rooms and start a lab. It is the same one your students get, only with other flags.' },
          { title: 'Updates', text: 'When a room has a newer version, the store shows Update. Press "update-available" under the line to see only those. A session that is already made keeps the version it has.' },
        ],
        link: { text: 'Open the store', path: '/store' },
      },
      {
        slug: 'accounts', title: 'Make accounts for a class',
        text: 'Paste the names. Every student gets a username and a password, and signs in with the class code.',
        lead: 'Students do not register. You make the accounts, so you always know who is who.',
        parts: [
          { title: 'Make the group', steps: ['Open Groups and make one with the name of the class.', 'Paste the names of the students, one on each line.', 'Print the accounts or save them as CSV before you leave the page. The passwords are shown only once.'] },
          { title: 'How students sign in', text: 'They choose Student, then type the class code, their username and the password. At the first sign-in they choose a password of their own.' },
          { title: 'A forgotten password', text: 'Open the group and press "New password" next to the student. The old one stops working at once.' },
        ],
        link: { text: 'Open your groups', path: '/groups' },
      },
      {
        slug: 'class-fits', title: 'See if the class fits',
        text: 'What the server can carry, and what to do when the memory is not enough, with or without Kali.',
        lead: 'pwnlabs counts it for you when you make a session, and once more before you start it. It warns, but it never stops you.',
        parts: [
          { title: 'What takes the memory', text: 'Most rooms take 35 to 170 MB for each student. A Kali desktop takes about ten times more, so it is the first thing to turn off when the class does not fit.' },
          { title: 'More labs for each student', text: 'The owner chooses on the Server page how many labs a student may keep open at once. pwnlabs then counts the worst case: everybody in that many of the heaviest rooms, for the whole lesson.' },
          { title: 'Two classes at once', text: 'A session that runs counts with its whole class, also before everybody has started. If another class is working, the session says about when it ends and whether waiting helps.' },
          { title: 'When not everybody fits', steps: ['Turn Kali off and let students use their own machine.', 'Choose rooms that take less memory.', 'Split the class, or start the session after the other class.', 'Ask the owner of the server to give the labs more memory, on the Server page.'] },
          { title: 'Keep some memory for yourself', text: 'If the computer does other things too, the owner can pull the bar on the Server page to the left. The labs then use only that much.' },
        ],
        link: { text: 'See the server', path: '/server' },
      },
      {
        slug: 'ai-rooms', title: 'Set up the AI rooms',
        text: 'With Ollama on the server, on another computer, or with your own API key.',
        lead: 'In some rooms students talk an AI out of its secrets. It runs on your server, so nothing they type leaves it, or a company answers through your own API key.',
        parts: [
          { title: 'Once for the server', text: 'Install Ollama from ollama.com on the computer that runs pwnlabs. It is the only program you install by hand.' },
          { title: 'The model', text: 'Installing an AI room also downloads the model it was tested with. That is a few GB, once. All AI rooms and all students share it.' },
          { title: 'Another model', steps: ['Open Rooms, press the room, then Change next to its AI model.', 'Choose a model. A smaller one helps a weaker graphics card.', 'pwnlabs solves the room with it first. Until that works, your sessions use the old one.'] },
          { title: 'Another computer', text: 'When the server has no good graphics card, its owner can choose another computer with Ollama or LM Studio. It is on the Server page, under AI models.' },
          { title: 'Your own API key', steps: ['Open the menu under your name and press AI for your rooms.', 'Type the address of the API and your key. Any company with an API compatible with OpenAI works, but a subscription for its chat does not.', 'Choose a model and how many answers each student gets, then save. pwnlabs solves every AI room with it first.'] },
          { title: 'What a key costs', text: 'You pay the company for each answer, and what students type goes there. After the last answer the AI stops for that student. You can give more while the session runs.' },
          { title: 'Slow answers', text: 'A model on the server answers one student at a time. Two different models in the same lesson are slower than one, when they do not fit on the graphics card together.' },
        ],
        link: { text: 'Open your rooms', path: '/rooms' },
      },
    ],
  },
  {
    name: 'During the lesson',
    topics: [
      {
        slug: 'board', title: 'Read the board',
        text: 'What the blocks mean, who is stuck and who is ahead.',
        lead: 'Every line is a student and every block is a room, in the order you chose. You never have to refresh: it changes while they work.',
        parts: [
          { title: 'Who needs you', text: 'Next to the board, pwnlabs lists the students who have not started and the ones who are stuck: a long time in one room, with many wrong flags. Press a name to see every step they took.' },
          { title: 'By time', text: 'The same blocks, as wide as the time spent in each room. It shows who rushed and who sat in one place.' },
          { title: 'Points', text: 'Points follow the flags found. When two students have the same number, the one who got there first is ahead.' },
        ],
        link: { text: 'See your sessions', path: '/sessions' },
      },
      {
        slug: 'help', title: 'Help the class',
        text: 'Send a message, give more or less time, or pause the session.',
        lead: 'You can change a session while it runs. Students see it at once.',
        parts: [
          { title: 'Send a message', text: 'Write it next to the board. It appears over whatever page the students have open, and stays in their session.' },
          { title: 'Change the time', text: 'Add or take away any number of minutes for the whole class. For one student, press their name first.' },
          { title: 'More time for a lab', text: 'A lab stops after an hour. Students can add an hour twice, the second time only in the last 15 minutes. You can add an hour at any time: to one lab, after you press the name of the student, or to all of them under "Running labs".' },
          { title: 'Pause', text: 'Nobody can start a lab or send a flag during a pause. The labs stay on, and the lost time is given back when you continue.' },
        ],
      },
      {
        slug: 'kali', title: 'Watch a Kali screen',
        text: 'See what a student does in Kali. They are told before that you can.',
        lead: 'Kali is a Linux desktop with the usual tools, open in a tab of the browser. Students install nothing.',
        parts: [
          { title: 'Turn it on', text: 'Tick "Kali in the browser" when you make the session. Each student then opens it from the room or from the session.' },
          { title: 'Try it yourself', text: 'Start a room that is best done in Kali from the Rooms page, and open Kali from its lab. It needs no session.' },
          { title: 'Watch', text: 'Press the screen icon next to a name on the board. You see the screen and cannot touch it. The names at the top take you to the other students.' },
          { title: 'Flags', text: 'Students send them from Kali too, with the Flag button at the top right. Text they select in a terminal is copied at once, so they only paste it there.' },
          { title: 'What students should know', text: 'It reaches only their own labs, not the internet. It stops 15 minutes after they close the tab, and the files in it are lost.' },
        ],
      },
      {
        slug: 'exam', title: 'Give an exam',
        text: 'No hints, no leaderboard, one sign-in for each student.',
        lead: 'Tick "Exam" when you make the session. Everything else works as in a lesson.',
        parts: [
          { title: 'What changes', text: 'Students see no hints and no leaderboard. An account works in one place at a time: signing in somewhere else ends the first one, in at most 15 minutes.' },
          { title: 'What helps against copying', text: 'Every student has flags of their own, so passing one on does not work, and you see who tried. You also see who signed in on another device, under "Worth a look". It can be innocent, such as a computer that broke, so ask first.' },
          { title: 'More time for one student', text: 'Press their name on the board, then "Change time". Only their session gets longer.' },
        ],
        link: { text: 'New session', path: '/sessions/new' },
      },
      {
        slug: 'duel', title: 'Run a duel',
        text: 'Two students get the same broken site, repair their own and attack the other.',
        lead: 'A duel is a room for two. Type "duel" in the store to find them.',
        parts: [
          { title: 'How it starts', text: 'A student presses "Look for a rival" and waits. The next classmate who presses it becomes the rival, and the duel starts for both.' },
          { title: 'An odd number of students', text: 'One of them waits until somebody finishes. Put a room for one in the same session, so they have something to do.' },
          { title: 'Time', text: 'A pause stops the clock of the duel too. Minutes given to one player count once the other has them as well.' },
        ],
      },
    ],
  },
  {
    name: 'After the lesson',
    topics: [
      {
        slug: 'results', title: 'Keep the results',
        text: 'The board stays as it was. Open it any time, or save the results as a CSV file.',
        lead: 'When the time is over the labs stop and the session closes by itself. Nothing is lost.',
        parts: [
          { title: 'For your grades', text: 'Press "Save results as CSV" on a closed session. The file has the points, the flags found in each room and the wrong ones. Excel and Google Sheets open it.' },
          { title: 'For one student', text: 'Press their name, then "Save log". It has everything they did, with the time.' },
          { title: 'What deletes results', text: 'Deleting a session, a student, a group or a room you made deletes their results too. Removing a room of the store from your list does not.' },
        ],
        link: { text: 'See your sessions', path: '/sessions' },
      },
      {
        slug: 'copied-flag', title: 'When a flag was copied',
        text: 'Every lab has its own flags, so the flag of a classmate is refused and you see whose it was.',
        lead: 'A flag looks like pwnlabs{...} and is made for one lab. In the lab of anybody else it is wrong.',
        parts: [
          { title: 'What you see', text: 'The block turns striped, and the list next to the board starts with the student and the name of the classmate. Press it to see when it happened.' },
          { title: 'What the student sees', text: 'Only that the flag is wrong. What you do next is up to you: pwnlabs takes no points away.' },
        ],
      },
    ],
  },
  {
    name: 'More',
    topics: [
      {
        slug: 'own-room', title: 'Make your own room',
        text: 'Download the template, change it and upload it. The server builds it and checks that it can be solved.',
        lead: 'The template is a small room that already works. Change it into yours, or give it to an AI assistant with the text in PROMPT.md.',
        parts: [
          { title: 'From the template to your class', steps: ['Press "Download room template", at the top of Rooms.', 'Change room.json, the application and solve.py.', 'Make a zip of the folder and press "Upload a room".', 'Wait for the test. The log next to the list shows what happened.'] },
          { title: 'With solve.py', text: 'pwnlabs solves two copies with different flags, so it knows the room works. Without it, you solve the room once before you can use it in a session.' },
          { title: 'Who sees it', text: 'Only you and the students of your sessions. To give it to other schools, propose it for the public store.' },
        ],
        link: { text: 'Open your rooms', path: '/rooms' },
      },
      {
        slug: 'several-teachers', title: 'Several teachers on one server',
        text: 'Invite them, and see what happens when two classes work at the same time.',
        lead: 'One teacher is the owner and looks after the server. The others have groups, rooms and sessions of their own.',
        parts: [
          { title: 'Invite somebody', text: 'The owner presses "Invite a teacher" on the Server page and sends the link. It works once, for a few days.' },
          { title: 'Who sees what', text: 'Nobody sees the groups, students or results of another teacher, not even the owner.' },
          { title: 'What only the owner changes', text: 'How much memory the labs may use, how many run at once and how many each student may keep open, which AI models are deleted, and who has an account.' },
          { title: 'Two classes at the same time', text: 'They share the memory. Before you start a session, pwnlabs says if there is room for both.' },
        ],
        link: { text: 'See the server', path: '/server' },
      },
      {
        slug: 'problems', title: 'When something does not work',
        text: 'A lab that does not start, a forgotten password, a slow Kali.',
        lead: 'Most problems in a lesson have a quick answer.',
        parts: [
          { title: 'The lab does not start', text: 'A student who already has as many labs open as the server allows must stop one first. "The server is at full capacity" means that too many labs run: wait for one to stop, or ask the owner to raise the limit.' },
          { title: 'The page of the lab does not open', text: 'Give it a few seconds after the start. If it opens on the server but not on the devices of the students, their network cannot reach the ports of the labs.' },
          { title: 'A student forgot the password', text: 'Open the group and press "New password" next to their name.' },
          { title: 'A teacher forgot the password', text: 'Whoever looks after the server writes there "pwnlabs password" and the email of the teacher. Without an email, the new password is for the owner.' },
          { title: 'Kali is slow', text: 'Close the programs in it that are not used, above all VS Code. If it is slow for everybody, too many desktops run for the processor of the server.' },
          { title: 'The AI does not answer', text: 'Check that Ollama runs on the server. The Server page says so when it does not.' },
        ],
      },
    ],
  },
];

export const ALL_TOPICS = GUIDE_TOPICS.flatMap((group) => group.topics);

// The topics with all of these words in them, anywhere on their page.
export function findTopics(line: string): TopicGroup[] {
  const words = line.toLowerCase().split(/\s+/).filter(Boolean);
  const has = (topic: Topic) => {
    const page = [topic.title, topic.text, topic.lead, ...topic.parts.flatMap((part) => [part.title, part.text ?? '', ...(part.steps ?? [])])].join(' ').toLowerCase();
    return words.every((word) => page.includes(word));
  };
  return GUIDE_TOPICS.map((group) => ({ ...group, topics: group.topics.filter(has) })).filter((group) => group.topics.length);
}
