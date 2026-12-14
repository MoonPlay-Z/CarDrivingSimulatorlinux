ROOT := $(abspath $(dir $(lastword $(MAKEFILE_LIST))))

UNITY_EDITOR ?= $(ROOT)/work/tools/unity/Editor/Unity

ifeq ($(origin UNITY_PROJECT), undefined)
UNITY_PROJECT := $(shell if [ -d "$(ROOT)/work/game/ECDS/Assets" ]; then printf '%s' "$(ROOT)/work/game/ECDS"; else printf '%s' "$(ROOT)/game/ECDS"; fi)
endif

GAME ?= $(UNITY_PROJECT)/../build/ECDS.x86_64
ARGS ?=

.PHONY: help build run

help:
	@echo "make build  - compilar el juego Linux"
	@echo "make run    - recompilar y ejecutar el juego"
	@echo "make run ARGS='-drive'  - recompilar y ejecutar con autopilot"
	@echo "make run ARGS='-screen-width 1280 -screen-height 720'  - reducir fill rate"
	@echo "ECDS_BUILD_DIR=/ruta make build  - compilar en una carpeta alternativa"
	@echo "Overrides: UNITY_EDITOR=/ruta/Unity UNITY_PROJECT=/ruta/proyecto GAME=/ruta/ECDS.x86_64"

build:
	UNITY_EDITOR="$(UNITY_EDITOR)" UNITY_PROJECT="$(UNITY_PROJECT)" ./game/build_slice.sh

run: build
	GAME="$(GAME)" ./game/run_slice.sh $(ARGS)
