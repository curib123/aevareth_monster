"""Fetch the pinned official GeneralUser bank; retain its author's license."""
from pathlib import Path
import hashlib
import urllib.request

ROOT=Path(__file__).resolve().parents[2]
COMMIT='684543d5e5efaef08d02be50dcda8d552478fa60'
SHA256='9575028c7a1f589f5770fccc8cff2734566af40cd26ed836944e9a5152688cfe'
DEST=ROOT/'AudioProduction/GeneralUser-GS'
DEST.mkdir(parents=True,exist_ok=True)
bank=DEST/'GeneralUser-GS.sf2'
if not bank.exists():
    urllib.request.urlretrieve(f'https://raw.githubusercontent.com/mrbumpy409/GeneralUser-GS/{COMMIT}/GeneralUser-GS.sf2',bank)
if hashlib.sha256(bank.read_bytes()).hexdigest()!=SHA256:
    raise SystemExit('Instrument-bank hash mismatch; preserve file for inspection.')
urllib.request.urlretrieve(f'https://raw.githubusercontent.com/mrbumpy409/GeneralUser-GS/{COMMIT}/documentation/LICENSE.txt',DEST/'LICENSE.txt')
print(f'Verified {bank.name}: {SHA256}')
