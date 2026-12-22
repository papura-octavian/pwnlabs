PATTERN MATCH: WHAT IS IN THIS ARCHIVE

You work in the virus lab. A print shop sent you 16 files. You already know which ones are
infected. Your job is to describe each virus so well that a scanner recognises it in files
nobody has looked at yet.

  magpie/      4 files infected with the virus "Magpie"
  cuckoo/      4 files infected with the virus "Cuckoo"
  clean/       8 normal files, without a virus
  compare.py   a small program that shows what files have in common

The files are harmless imitations. Nothing in them can run.


WHAT IS A .PRN FILE?

A print job: the bytes a computer sends to a printer. It is not a text document, so an editor
shows gibberish. That is normal, the file is not broken. Nobody opens these files, we only
compare what is inside.


WHY THE CLEAN FILES?

To avoid false alarms. If your rule says "every file with the word X is infected" and a clean
file also contains X, the scanner blocks a good file. Look for something that is in all four
infected files and that tells them apart from the clean ones.


WHAT TO DO

You need Python 3. Open a terminal in this folder.

1. Magpie leaves readable text. Show the text that all four files share:

       python compare.py text magpie

   The last column says in how many clean files the same text appears.

2. Write a rule for Magpie on the page of the lab and test it.

3. Cuckoo leaves no text, only a few bytes near the end of the file. Show the last 64 bytes of
   each file, with the parts they share in [brackets]:

       python compare.py end cuckoo

4. Write a rule for Cuckoo and test it.

On Linux you can also use the usual tools: strings, xxd and grep.
