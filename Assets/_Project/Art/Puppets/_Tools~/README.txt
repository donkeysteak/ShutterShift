Puppet slicing tools (ignored by Unity because the folder name ends in ~).

  python build_puppets.py <folder with the 5 source sheets> <output folder>
  python preview.py <output folder> <preview image folder> Boy,Girl,GreenKodama,OchreKodama,Woman,Wraith

build_puppets.py cuts the source sheets in shutter_shift_puppets/puppets into part PNGs and writes
puppet_manifest.json (pivots, joints, sorting, variants). Copy the output over Assets/_Project/Art/Puppets,
then in Unity run: Shutter Shift > 1. Build Puppets. Needs Python 3 with numpy, Pillow and opencv-python.
