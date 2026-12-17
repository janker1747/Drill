"""Repair the existing Unity clips using original sheet sprite references only."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
ANIMATIONS = ROOT / "Assets/Art/Terrain/Animation"
SHEET_GUID = "6f0250f70866d1348a7850d52a3859f9"
template = (ANIMATIONS / "WheelAnimation/RightWheelRide.anim").read_text()


def clip(relative, frames, loop=True, fps=24):
    path = ANIMATIONS / relative
    name = path.stem
    # Explicit final hold/loop key makes the last sprite last a full frame.
    sequence = frames + [frames[0] if loop else frames[-1]]
    keys = "".join(f"    - time: {i / fps:.9f}\n      value: {{fileID: {sprite}, guid: {SHEET_GUID}, type: 3}}\n"
                   for i, sprite in enumerate(sequence))
    curve = ("  m_PPtrCurves:\n  - serializedVersion: 2\n    curve:\n" + keys
             + "    attribute: m_Sprite\n    path: \n    classID: 212\n    script: {fileID: 0}\n    flags: 2\n")
    text = re.sub(r"  m_Name: [^\n]+", f"  m_Name: {name}", template, count=1)
    text = re.sub(r"  m_PPtrCurves:.*?(?=  m_SampleRate:)", lambda _: curve, text, flags=re.S)
    text = re.sub(r"  m_SampleRate: [^\n]+", f"  m_SampleRate: {fps}", text)
    mapping = "".join(f"    - {{fileID: {sprite}, guid: {SHEET_GUID}, type: 3}}\n" for sprite in sequence)
    text = re.sub(r"    pptrCurveMapping:.*?(?=  m_AnimationClipSettings:)",
                  lambda _: "    pptrCurveMapping:\n" + mapping, text, flags=re.S)
    text = re.sub(r"    m_StopTime: [^\n]+", f"    m_StopTime: {len(frames) / fps:.9f}", text)
    text = re.sub(r"    m_LoopTime: [^\n]+", f"    m_LoopTime: {int(loop)}", text)
    path.write_text(text, encoding="utf-8")


right = [-1152846686033474562, -3361493321286144668, -8081909747719236625, -4625198986917342109]
left = [-7268339399745031954, 8118188457833652619, 2585408941621608770, -5911906260049555898]
drill = [980981787, -1084279308, 1062985873, 1609149237, -693879707, 985245183]
clip("WheelAnimation/RightWheelRide.anim", right)
clip("WheelAnimation/LeftWheelRide.anim", left)
clip("WheelAnimation/WheelIdle.anim", right[:1])
clip("WheelAnimation/WheelIdleLeft.anim", left[:1])
clip("DrillAnimation/Drilling.anim", drill)
clip("DrillAnimation/DrillIdle.anim", drill[:1])
idle_meta = ANIMATIONS / "DrillAnimation/DrillIdle.anim.meta"
if not idle_meta.exists():
    idle_meta.write_text("fileFormatVersion: 2\nguid: b60e668e68f44b1a9cfa8ac310872f1c\n"
                         "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 7400000\n"
                         "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")

for filename in ("RigthWheelController.controller", "LeftWheelController.controller"):
    path = ANIMATIONS / "WheelAnimation" / filename
    text = re.sub(r"  m_TransitionDuration: [^\n]+", "  m_TransitionDuration: 0", path.read_text())
    text = text.replace("    m_DefaultWeight: 0", "    m_DefaultWeight: 1")
    path.write_text(text, encoding="utf-8")

controller = (ANIMATIONS / "WheelAnimation/RigthWheelController.controller").read_text()
controller = controller.replace("RigthWheelController", "DrillAnimatorController")
controller = controller.replace("WheelIdle", "DrillIdle").replace("RightWheelRide", "Drilling")
controller = controller.replace("936d4c9c9f7f34247a4f0725a880b9d1", "b60e668e68f44b1a9cfa8ac310872f1c")
controller = controller.replace("9dd335d7bf788fb48b8f77094797a5ba", "936238782e0f14248b6462357e79bfb2")
(ANIMATIONS / "DrillAnimation/DrillAnimatorController.controller").write_text(controller, encoding="utf-8")
print("Configured looping tracks, six drill frames, static idle poses and instant transitions.")
