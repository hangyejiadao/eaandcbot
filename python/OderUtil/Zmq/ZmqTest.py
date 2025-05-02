import unittest

import  ZmqUtil
class MyTestCase(unittest.TestCase):
    def test_something(self):
        self.assertEqual(True, True)  # add assertion here
    def test_zmq(self):
        obj= ZmqUtil.ZmqUtil("tcp://127.0.0.1:5559")
        obj.Request("test");

if __name__ == '__main__':
    unittest.main()
