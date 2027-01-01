"""Who turns on the results page: one row a class. build_victory.py and build_hero.py read it.
  name: his name in the kit; game: his name in the game, if it is another. Which of the kit's files is in versions.json.
  navy: his team cloth is the navy cloth on his upper body, repainted in this blue (else everything teal on him is the team's).
  newer: this rig is not the one under the game's match model, so only the detailed model plays these clips.
  page: where he stands on the results page and his size there, as approved, if not 326 and 368.
  most: his largest size there in the win, smaller than the room page_room.py finds, because a thrown tool left the picture in the game.
  holds: the hand and the bone of what it holds, if not the right hand and its slot. lamp: what she holds shines, and the page makes it
  brighter and darker: in the body picture its alpha says how much each point shines.
  own_glow: what glows on him is nobody's team colour. cloth: how much brighter his team cloth is painted. All as in build_fighter.py."""
CAST = {
 'miner': dict(name='Miner', tool='PickHammer', navy='#3E78C6'),
 'warrior': dict(name='Warrior', tool='CleaverAndShield'),
 'farmer': dict(name='Farmer', tool='SeedStaff', cloth=1.2),
 'demolitionist': dict(name='Demolitionist', game='Demolitions', tool='PryBar', cloth=1.4, most=357),
 'builder': dict(name='Builder', tool='Mallet', cloth=1.4, own_glow=True, page=(360, 320)),
 'healer': dict(name='Healer', tool='Lantern', cloth=1.2, own_glow=True, holds=('hand.l', 'ToolLantern'), lamp=True),
}
import json, os
for w, v in json.load(open(os.path.dirname(os.path.abspath(__file__)) + '/versions.json')).items(): CAST[w]['version'] = v
SIDE = {'.L': '.l', '.R': '.r'}
RENAME = {'Hips': 'hips', 'Spine': 'spine', 'Chest': 'chest', 'Neck': 'neck', 'Head': 'head'}      # as in build_fighter.py
for a, b in SIDE.items():
    RENAME.update({'UpperArm' + a: 'upperarm' + b, 'LowerArm' + a: 'lowerarm' + b, 'Hand' + a: 'hand' + b, 'Tool' + a: 'handslot' + b,
                   'UpperLeg' + a: 'upperleg' + b, 'LowerLeg' + a: 'lowerleg' + b, 'Foot' + a: 'foot' + b, 'Toe' + a: 'toes' + b})
EYES = [n + s for n in ('Eye', 'LidUp', 'LidLow') for s in SIDE]            # the game moves the face, so every clip holds it still
