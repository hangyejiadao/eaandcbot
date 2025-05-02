import unittest
import ConfigUtil as configutil
import json
class MyTestCase(unittest.TestCase):
    def test_something(self):
        self.assertEqual(True, False)  # add assertion here
    def test(self):
        config=configutil.ConfigUtil()
        data= config.getData("./config.json")
        print(data["time"])
        print("asdfasdf")


if __name__ == '__main__':
    unittest.main()
