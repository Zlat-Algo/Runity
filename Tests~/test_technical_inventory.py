import importlib.util
from pathlib import Path
import unittest

path = Path(__file__).resolve().parents[1] / "Tools~/technical_inventory.py"
spec = importlib.util.spec_from_file_location("technical_inventory", path)
inventory = importlib.util.module_from_spec(spec)
spec.loader.exec_module(inventory)


def member(name, kind, typ, mods=None, **extra):
    return dict(name=name, kind=kind, type=typ, modifiers=mods or ["public"],
                attributes=[], docs=[], line=1, initializer=None, accessors=None,
                parameters=None, assignments=[], calls=[], **extra)


def typ(name, bases, members=(), kind="class"):
    return dict(name=name, fullName=name, source=f"Runtime/{name}.cs", line=1,
                kind=kind, bases=bases, modifiers=["public"], attributes=[], docs=[],
                condition="", members=list(members))


class TechnicalInventoryTests(unittest.TestCase):
    def test_inheritance_does_not_inherit_interface_members(self):
        types = [typ("Компонент", ["MonoBehaviour"]),
                 typ("ITest", [], [member("InterfaceOnly", "method", "void")], "interface"),
                 typ("Child", ["Компонент", "ITest"], [member("Run", "method", "void")])]
        result = {c["name"]: c for c in inventory.aggregate(dict(types=types))}
        self.assertEqual([m["name"] for m in result["Child"]["members"]], ["Run"])

    def test_defaults_and_event_scope(self):
        field = member("_speed", "field", "float")
        field["initializer"] = "2f"
        prop = member("speed", "property", "float")
        prop["accessors"] = "get, set"
        prop["assignments"] = [{"expression": "_speed = value", "line": 4}]
        types = [typ("Компонент", ["MonoBehaviour"]),
                 typ("Base", ["Компонент"], [member("HiddenAction", "method", "void")]),
                 typ("Child", ["Base"], [field, prop])]
        child = next(c for c in inventory.aggregate(dict(types=types)) if c["name"] == "Child")
        members = {m["name"]: m for m in child["members"]}
        self.assertEqual(members["speed"]["eventAction"], "yes-by-type")
        self.assertEqual(members["speed"]["defaultEvidence"]["backingFields"][0]["initializer"], "2f")
        self.assertEqual(members["HiddenAction"]["eventAction"], "yes-by-type")

    def test_xml_description(self):
        self.assertEqual(inventory.description(["/// <summary>Скорость &amp; время</summary>"]),
                         "Скорость & время")


if __name__ == "__main__":
    unittest.main()
