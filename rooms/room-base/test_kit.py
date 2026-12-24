"""The check of written answers. Run from this folder (it is not part of the image):
    docker run --rm -v "${PWD}:/app" pwnlabs/room-base:latest python -m unittest test_kit
"""
import unittest
from unittest.mock import patch

from kit import Room


class AnswerTests(unittest.TestCase):
    def setUp(self):
        self.time = 1000.0
        clock = patch("kit.time.monotonic", lambda: self.time)
        clock.start()
        self.addCleanup(clock.stop)
        room = Room("Test", first=("First", ""), second=("Second", ""))
        room.answers({"first": ["red"], "second": ["blue", ("sky.cloud.example", "cloud.example")]})
        self.page = room.app.test_client()

    def send(self, key, *answers):
        return self.page.post("/api/answer", json={"key": key, "answers": answers})

    def test_a_try_too_soon_is_not_called_wrong_and_says_how_long_to_wait(self):
        self.assertFalse(self.send("first", "green").json["correct"])
        self.time += 1.5
        early = self.send("first", "red")
        self.assertEqual((429, 4), (early.status_code, early.json["wait"]))
        self.assertIn("not checked", early.json["error"])
        self.assertNotIn("correct", early.json)
        self.time += 4
        self.assertTrue(self.send("first", "red").json["correct"])

    def test_a_wrong_answer_does_not_hold_up_another_question(self):
        self.send("first", "green")
        self.assertTrue(self.send("second", "blue", "cloud.example").json["correct"])

    def test_a_right_answer_starts_no_wait(self):
        self.send("first", "red")
        self.assertTrue(self.send("first", " RED ").json["correct"])

    def test_a_field_may_have_more_than_one_right_answer(self):
        self.assertTrue(self.send("second", "blue", "sky.cloud.example").json["correct"])
        self.assertTrue(self.send("second", "blue", "cloud.example").json["correct"])
        self.assertFalse(self.send("second", "blue", "example").json["correct"])

    def test_a_missing_field_is_wrong(self):
        self.assertFalse(self.send("second", "blue").json["correct"])


if __name__ == "__main__":
    unittest.main()
