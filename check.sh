#!/bin/sh
# Runs every check. Use --full to include the slow tests.
set -e
cd "$(dirname "$0")"
python3 plans/plan.py check
python3 -m unittest discover -s plans -q
