import json

class ConfigUtil:

    def __init__(self):
        pass
    def getData(self,path:str):
        content = ""
        with open(path, "r", encoding="utf-8") as f:
            content = f.read()
            data = json.loads(content)
            return data