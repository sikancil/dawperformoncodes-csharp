#!/bin/bash
# =============================================================================
# DAWPerformOnCodes C# - Service Manager (Interactive & CLI Wrapper)
# =============================================================================
#
# This script provides both interactive mode (default) and CLI mode for
# managing all C# services (REST API, WebSocket, Vue Frontend).
#
# USAGE:
#
#   Interactive Mode (default):
#     ./run.sh           # Shows interactive menu with arrow key selection
#     ./run.sh -i        # Same as above (explicit interactive)
#
#   CLI Mode (Non-Interactive):
#     ./run.sh --help                  # Show this help
#     ./run.sh build                   # Build all services
#     ./run.sh build-api               # Build REST API only
#     ./run.sh build-websocket         # Build WebSocket only
#     ./run.sh build-frontend          # Build Vue Frontend only
#     ./run.sh start-all [opts]        # Start all services
#     ./run.sh start-api [opts]        # Start REST API only
#     ./run.sh start-websocket [opts]   # Start WebSocket only
#     ./run.sh start-frontend [opts]   # Start Vue Frontend only
#     ./run.sh stop                     # Stop all services
#     ./run.sh status                   # Show service status
#     ./run.sh deploy                   # Deploy all services (Fly.io)
#     ./run.sh deploy-api              # Deploy REST API only
#     ./run.sh deploy-websocket        # Deploy WebSocket only
#     ./run.sh deploy-frontend         # Deploy Vue Frontend only
#     ./run.sh test [opts]              # Run tests
#
#   Options (passed through to bin scripts):
#     --build      Build before starting
#     --dev        Development mode
#     --port PORT  Override port
#     --logs       Show logs in foreground
#     --no-creds   Skip credential prompting
#     --dry-run    Show deployment summary without deploying
#     --api        Test API only (for test command)
#     --unit       Run unit tests (for test command)
#
# EXAMPLES:
#   # Interactive mode (arrow key selection)
#   ./run.sh
#
#   # CLI mode examples
#   ./run.sh build                    # Build all services
#   ./run.sh start-all --build       # Build and start all services
#   ./run.sh start-api --dev --port 8080
#   ./run.sh stop
#   ./run.sh status
#   ./run.sh deploy                   # Deploy all to Fly.io
#   ./run.sh test --api
#
# SERVICES:
#   - REST API:         Port 15000 (http://localhost:15000)
#   - WebSocket:        Port 15100 (http://localhost:15100)
#   - Vue Frontend:     Port 15173 (http://localhost:15173)
#
# =============================================================================

set -euo pipefail

# Script directory
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BIN_DIR="$SCRIPT_DIR/bin"

# Colors
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
CYAN='\033[0;36m'
BOLD='\033[1m'
NC='\033[0m'

# ============================================================================
# CLI MODE: Handle non-interactive commands
# ============================================================================

cli_mode() {
  local command="$1"
  shift

  case "$command" in
    build)
      build_all
      ;;
    build-api)
      build_api
      ;;
    build-websocket)
      build_websocket
      ;;
    build-frontend)
      build_frontend
      ;;
    start-all)
      exec "$BIN_DIR/start-all.sh" "$@"
      ;;
    start-api)
      exec "$BIN_DIR/start-rest-api.sh" "$@"
      ;;
    start-websocket)
      exec "$BIN_DIR/start-websocket.sh" "$@"
      ;;
    start-frontend)
      start_frontend "$@"
      ;;
    stop)
      stop_all
      ;;
    status)
      show_status
      ;;
    deploy)
      # Pass all arguments through, including --dry-run
      deploy_all "$@"
      ;;
    deploy-api)
      # Pass all arguments through, including --dry-run
      deploy_api "$@"
      ;;
    deploy-websocket)
      # Pass all arguments through, including --dry-run
      deploy_websocket "$@"
      ;;
    deploy-frontend)
      # Pass all arguments through, including --dry-run
      deploy_frontend "$@"
      ;;
    test)
      exec "$BIN_DIR/test.sh" "$@"
      ;;
    "")
      # No command given, show help
      show_help
      exit 0
      ;;
    *)
      echo -e "${RED}Error: Unknown command '$command'${NC}"
      echo ""
      show_help
      exit 1
      ;;
  esac
}

# ============================================================================
# BUILD FUNCTIONS
# ============================================================================

build_api() {
  echo -e "${BLUE}Building REST API...${NC}"
  cd "$SCRIPT_DIR/rest_api"
  dotnet build --configuration Release
  echo -e "${GREEN}✓ REST API built successfully${NC}"
}

build_websocket() {
  echo -e "${BLUE}Building WebSocket service...${NC}"
  cd "$SCRIPT_DIR/websocket"
  dotnet build --configuration Release
  echo -e "${GREEN}✓ WebSocket service built successfully${NC}"
}

build_frontend() {
  echo -e "${BLUE}Building Vue Frontend...${NC}"
  cd "$SCRIPT_DIR/vue_frontend"
  npm run build
  echo -e "${GREEN}✓ Vue Frontend built successfully${NC}"
}

build_all() {
  echo -e "${BLUE}========================================${NC}"
  echo -e "${BLUE}  Building All Services${NC}"
  echo -e "${BLUE}========================================${NC}"
  echo ""

  build_api
  echo ""

  build_websocket
  echo ""

  build_frontend
  echo ""

  echo -e "${GREEN}========================================${NC}"
  echo -e "${GREEN}  All Services Built Successfully!${NC}"
  echo -e "${GREEN}========================================${NC}"
}

# ============================================================================
# START FUNCTIONS
# ============================================================================

start_frontend() {
  echo -e "${BLUE}Starting Vue Frontend...${NC}"
  cd "$SCRIPT_DIR/vue_frontend"
  npm run dev
}

# ============================================================================
# STOP FUNCTIONS
# ============================================================================

stop_all() {
  echo -e "${BLUE}========================================${NC}"
  echo -e "${BLUE}  Stopping All Services${NC}"
  echo -e "${BLUE}========================================${NC}"
  echo ""

  # Stop existing services using bin script
  if [ -f "$BIN_DIR/stop-all.sh" ]; then
    "$BIN_DIR/stop-all.sh"
  fi

  # Stop Vue Frontend (Vite dev server)
  if lsof -i :15173 -sTCP:LISTEN -t >/dev/null 2>&1; then
    echo -e "${YELLOW}Stopping Vue Frontend (port 15173)...${NC}"
    lsof -ti :15173 | xargs kill -9 2>/dev/null || true
  fi

  echo -e "${GREEN}✓ All services stopped${NC}"
}

# ============================================================================
# STATUS FUNCTIONS
# ============================================================================

show_status() {
  echo "========================================"
  echo "  DAWPerformOnCodes C# - Service Status"
  echo "========================================"
  echo ""

  # Check REST API
  if lsof -i :15000 -sTCP:LISTEN -t >/dev/null 2>&1; then
    PID=$(lsof -i :15000 -sTCP:LISTEN -t | head -1)
    echo -e "${GREEN}✓${NC} REST API"
    echo -e "   Port: ${CYAN}15000${NC} | PID: ${CYAN}$PID${NC}"
  else
    echo -e "${RED}✗${NC} REST API"
    echo -e "   Port: ${CYAN}15000${NC} | ${RED}Not running${NC}"
  fi

  # Check WebSocket
  if lsof -i :15100 -sTCP:LISTEN -t >/dev/null 2>&1; then
    PID=$(lsof -i :15100 -sTCP:LISTEN -t | head -1)
    echo -e "${GREEN}✓${NC} WebSocket/SignalR"
    echo -e "   Port: ${CYAN}15100${NC} | PID: ${CYAN}$PID${NC}"
  else
    echo -e "${RED}✗${NC} WebSocket/SignalR"
    echo -e "   Port: ${CYAN}15100${NC} | ${RED}Not running${NC}"
  fi

  # Check Vue Frontend
  if lsof -i :15173 -sTCP:LISTEN -t >/dev/null 2>&1; then
    PID=$(lsof -i :15173 -sTCP:LISTEN -t | head -1)
    echo -e "${GREEN}✓${NC} Vue Frontend"
    echo -e "   Port: ${CYAN}15173${NC} | PID: ${CYAN}$PID${NC}"
  else
    echo -e "${RED}✗${NC} Vue Frontend"
    echo -e "   Port: ${CYAN}15173${NC} | ${RED}Not running${NC}"
  fi

  echo ""
  echo "Quick Links:"
  echo "  - REST API:     http://localhost:15000"
  echo "  - Swagger UI:   http://localhost:15000/swagger"
  echo "  - Chat Hub:     http://localhost:15100/chathub"
  echo "  - Chat UI:      http://localhost:15100"
  echo "  - Vue Frontend: http://localhost:15173"
  echo ""
}

# ============================================================================
# DEPLOY FUNCTIONS
# ============================================================================

# Check for dry-run flag in arguments
check_dry_run() {
  for arg in "$@"; do
    if [ "$arg" = "--dry-run" ]; then
      echo "true"
      return 0
    fi
  done
  echo "false"
}

deploy_api() {
  local dry_run=$(check_dry_run "$@")

  echo -e "${BLUE}========================================${NC}"
  echo -e "${BLUE}  Fly.io Deployment Summary${NC}"
  echo -e "${BLUE}========================================${NC}"
  echo ""
  echo -e "${CYAN}Service:${NC} REST API"
  echo -e "${CYAN}App Name:${NC} dawperformoncodes-csharp-api"
  echo -e "${CYAN}Directory:${NC} $SCRIPT_DIR/rest_api"
  echo ""
  echo -e "${YELLOW}Configuration:${NC}"
  echo "  - Port: 15000"
  echo "  - Database: SQLite (persistent volume: /data)"
  echo "  - Health Check: /health"
  echo ""
  echo -e "${BOLD}Fly.io App:${NC} https://dawperformoncodes-csharp-api.fly.dev"
  echo ""

  # Check for required secrets
  echo -e "${YELLOW}Required Secrets (set via flyctl secrets set):${NC}"
  echo "  - None required for REST API"
  echo ""

  if [ "$dry_run" = "true" ]; then
    echo -e "${CYAN}========================================${NC}"
    echo -e "${CYAN}  DRY RUN - Skipping Actual Deployment${NC}"
    echo -e "${CYAN}========================================${NC}"
    echo ""
    echo "Command that would be executed:"
    echo "  $ fly deploy"
    echo ""
    return 0
  fi

  # Final confirmation
  echo -ne "${RED}Proceed with deployment? (yes/no): ${NC}"
  read -r confirmation
  if [[ ! "$confirmation" =~ ^[Yy][Ee][Ss]$ ]]; then
    echo -e "${YELLOW}Deployment cancelled.${NC}"
    return 1
  fi

  echo ""
  echo -e "${BLUE}Deploying REST API to Fly.io...${NC}"
  cd "$SCRIPT_DIR/rest_api"
  fly deploy
  echo ""
  echo -e "${GREEN}========================================${NC}"
  echo -e "${GREEN}✓ REST API Deployed Successfully!${NC}"
  echo -e "${GREEN}========================================${NC}"
  echo -e "${BOLD}URL:${NC} https://dawperformoncodes-csharp-api.fly.dev"
}

deploy_websocket() {
  local dry_run=$(check_dry_run "$@")

  echo -e "${BLUE}========================================${NC}"
  echo -e "${BLUE}  Fly.io Deployment Summary${NC}"
  echo -e "${BLUE}========================================${NC}"
  echo ""
  echo -e "${CYAN}Service:${NC} WebSocket/SignalR"
  echo -e "${CYAN}App Name:${NC} dawperformoncodes-csharp-websocket"
  echo -e "${CYAN}Directory:${NC} $SCRIPT_DIR/websocket"
  echo ""
  echo -e "${YELLOW}Configuration:${NC}"
  echo "  - Port: 15100"
  echo "  - WebSocket Hub: /chathub"
  echo "  - MCP Server: https://dawperformoncodes-csharp-api.fly.dev"
  echo ""
  echo -e "${YELLOW}Required Secrets (set via flyctl secrets set):${NC}"
  echo "  - AI__ProviderApiKey (OpenAI API key)"
  echo "  - Optional: AI__ProviderBaseUrl, AI__ProviderModel"
  echo ""
  echo -e "${BOLD}Fly.io App:${NC} https://dawperformoncodes-csharp-websocket.fly.dev"
  echo ""

  # Check if AI API key is set
  cd "$SCRIPT_DIR/websocket"
  if ! flyctl secrets list 2>/dev/null | grep -q "AI__ProviderApiKey"; then
    echo -e "${RED}⚠️  WARNING: AI__ProviderApiKey secret is not set!${NC}"
    echo ""
    echo "To set your API key:"
    echo "  cd websocket && flyctl secrets set AI__ProviderApiKey=\"sk_live_YOUR_KEY_HERE\""
    echo ""

    if [ "$dry_run" = "false" ]; then
      echo -ne "${RED}Deploy anyway without AI? (yes/no): ${NC}"
      read -r proceed_anyway
      if [[ ! "$proceed_anyway" =~ ^[Yy][Ee][Ss]$ ]]; then
        echo -e "${YELLOW}Deployment cancelled.${NC}"
        return 1
      fi
      echo ""
    fi
  fi

  if [ "$dry_run" = "true" ]; then
    echo -e "${CYAN}========================================${NC}"
    echo -e "${CYAN}  DRY RUN - Skipping Actual Deployment${NC}"
    echo -e "${CYAN}========================================${NC}"
    echo ""
    echo "Command that would be executed:"
    echo "  $ fly deploy"
    echo ""
    return 0
  fi

  # Final confirmation
  echo ""
  echo -ne "${RED}Proceed with deployment? (yes/no): ${NC}"
  read -r confirmation
  if [[ ! "$confirmation" =~ ^[Yy][Ee][Ss]$ ]]; then
    echo -e "${YELLOW}Deployment cancelled.${NC}"
    return 1
  fi

  echo ""
  echo -e "${BLUE}Deploying WebSocket to Fly.io...${NC}"
  fly deploy
  echo ""
  echo -e "${GREEN}========================================${NC}"
  echo -e "${GREEN}✓ WebSocket Deployed Successfully!${NC}"
  echo -e "${GREEN}========================================${NC}"
  echo -e "${BOLD}URL:${NC} https://dawperformoncodes-csharp-websocket.fly.dev"
}

deploy_frontend() {
  local dry_run=$(check_dry_run "$@")

  echo -e "${BLUE}========================================${NC}"
  echo -e "${BLUE}  Fly.io Deployment Summary${NC}"
  echo -e "${BLUE}========================================${NC}"
  echo ""
  echo -e "${CYAN}Service:${NC} Vue Frontend"
  echo -e "${CYAN}App Name:${NC} dawperformoncodes-csharp-vue"
  echo -e "${CYAN}Directory:${NC} $SCRIPT_DIR/vue_frontend"
  echo ""
  echo -e "${YELLOW}Configuration:${NC}"
  echo "  - Port: 15173"
  echo "  - Backend API: https://dawperformoncodes-csharp-api.fly.dev"
  echo "  - WebSocket Hub: https://dawperformoncodes-csharp-websocket.fly.dev/chathub"
  echo ""
  echo -e "${BOLD}Fly.io App:${NC} https://dawperformoncodes-csharp-vue.fly.dev"
  echo ""

  if [ "$dry_run" = "true" ]; then
    echo -e "${CYAN}========================================${NC}"
    echo -e "${CYAN}  DRY RUN - Skipping Actual Deployment${NC}"
    echo -e "${CYAN}========================================${NC}"
    echo ""
    echo "Command that would be executed:"
    echo "  $ fly deploy"
    echo ""
    return 0
  fi

  # Final confirmation
  echo -ne "${RED}Proceed with deployment? (yes/no): ${NC}"
  read -r confirmation
  if [[ ! "$confirmation" =~ ^[Yy][Ee][Ss]$ ]]; then
    echo -e "${YELLOW}Deployment cancelled.${NC}"
    return 1
  fi

  echo ""
  echo -e "${BLUE}Deploying Vue Frontend to Fly.io...${NC}"
  cd "$SCRIPT_DIR/vue_frontend"
  fly deploy
  echo ""
  echo -e "${GREEN}========================================${NC}"
  echo -e "${GREEN}✓ Vue Frontend Deployed Successfully!${NC}"
  echo -e "${GREEN}========================================${NC}"
  echo -e "${BOLD}URL:${NC} https://dawperformoncodes-csharp-vue.fly.dev"
}

deploy_all() {
  local dry_run=$(check_dry_run "$@")

  echo -e "${BLUE}========================================${NC}"
  echo -e "${BLUE}  Fly.io Deployment - All Services${NC}"
  echo -e "${BLUE}========================================${NC}"
  echo ""
  echo -e "${CYAN}Services to deploy:${NC}"
  echo "  1. REST API         (dawperformoncodes-csharp-api.fly.dev)"
  echo "  2. WebSocket        (dawperformoncodes-csharp-websocket.fly.dev)"
  echo "  3. Vue Frontend     (dawperformoncodes-csharp-vue.fly.dev)"
  echo ""
  echo -e "${YELLOW}Deployment order:${NC}"
  echo "  REST API → WebSocket → Frontend"
  echo ""
  echo -e "${YELLOW}Required for WebSocket:${NC}"
  echo "  - AI__ProviderApiKey secret must be set"
  echo ""
  echo -e "${YELLOW}Dependencies:${NC}"
  echo "  - WebSocket requires REST API (MCP server)"
  echo "  - Frontend requires both REST API and WebSocket"
  echo ""

  # Check if AI API key is set for WebSocket (only in non-dry-run mode)
  if [ "$dry_run" = "false" ]; then
    cd "$SCRIPT_DIR/websocket"
    if ! flyctl secrets list 2>/dev/null | grep -q "AI__ProviderApiKey"; then
      echo -e "${RED}⚠️  WARNING: AI__ProviderApiKey secret is not set!${NC}"
      echo ""
      echo "To set your API key:"
      echo "  cd websocket && flyctl secrets set AI__ProviderApiKey=\"sk_live_YOUR_KEY_HERE\""
      echo ""
      echo -ne "${RED}Deploy anyway without AI? (yes/no): ${NC}"
      read -r proceed_anyway
      if [[ ! "$proceed_anyway" =~ ^[Yy][Ee][Ss]$ ]]; then
        echo -e "${YELLOW}Deployment cancelled.${NC}"
        return 1
      fi
    fi
    cd "$SCRIPT_DIR"

    # Final confirmation (only in non-dry-run mode)
    echo ""
    echo -ne "${RED}Proceed with deploying ALL services? (yes/no): ${NC}"
    read -r confirmation
    if [[ ! "$confirmation" =~ ^[Yy][Ee][Ss]$ ]]; then
      echo -e "${YELLOW}Deployment cancelled.${NC}"
      return 1
    fi
  else
    echo -e "${CYAN}========================================${NC}"
    echo -e "${CYAN}  DRY RUN MODE - No Actual Deployment${NC}"
    echo -e "${CYAN}========================================${NC}"
    echo ""
  fi

  echo ""
  echo -e "${BLUE}========================================${NC}"
  echo -e "${BLUE}  Starting Deployment...${NC}"
  echo -e "${BLUE}========================================${NC}"
  echo ""

  # Pass --dry-run flag to individual deploy functions if in dry-run mode
  if [ "$dry_run" = "true" ]; then
    deploy_api --dry-run
    echo ""
    echo -e "${BLUE}Waiting 2 seconds before next dry-run...${NC}"
    sleep 2
    echo ""

    deploy_websocket --dry-run
    echo ""
    echo -e "${BLUE}Waiting 2 seconds before next dry-run...${NC}"
    sleep 2
    echo ""

    deploy_frontend --dry-run
    echo ""

    echo -e "${GREEN}========================================${NC}"
    echo -e "${GREEN}  Dry Run Complete - No Services Deployed${NC}"
    echo -e "${GREEN}========================================${NC}"
    echo ""
  else
    deploy_api
    echo ""
    echo -e "${BLUE}Waiting 5 seconds before next deployment...${NC}"
    sleep 5
    echo ""

    deploy_websocket
    echo ""
    echo -e "${BLUE}Waiting 5 seconds before next deployment...${NC}"
    sleep 5
    echo ""

    deploy_frontend
    echo ""

    echo -e "${GREEN}========================================${NC}"
    echo -e "${GREEN}  All Services Deployed Successfully!${NC}"
    echo -e "${GREEN}========================================${NC}"
  fi

  echo ""
  echo -e "${BOLD}Service URLs:${NC}"
  echo "  REST API:    https://dawperformoncodes-csharp-api.fly.dev"
  echo "  WebSocket:   https://dawperformoncodes-csharp-websocket.fly.dev"
  echo "  Frontend:    https://dawperformoncodes-csharp-vue.fly.dev"
  echo ""
}

# ============================================================================
# HELP: Show usage information
# ============================================================================

show_help() {
  cat << 'EOF'
========================================
  DAWPerformOnCodes C# - Service Manager
========================================

INTERACTIVE MODE (default):
  ./run.sh           # Launch interactive menu
  ./run.sh -i        # Same as above

CLI MODE (Non-Interactive):

BUILD COMMANDS:
  ./run.sh build                   # Build all services
  ./run.sh build-api               # Build REST API only
  ./run.sh build-websocket         # Build WebSocket only
  ./run.sh build-frontend          # Build Vue Frontend only

START COMMANDS:
  ./run.sh start-all [opts]        # Start all services
  ./run.sh start-api [opts]        # Start REST API only
  ./run.sh start-websocket [opts]   # Start WebSocket only
  ./run.sh start-frontend [opts]   # Start Vue Frontend only

MANAGEMENT COMMANDS:
  ./run.sh stop                     # Stop all services
  ./run.sh status                   # Show service status
  ./run.sh test [opts]              # Run tests

DEPLOY COMMANDS:
  ./run.sh deploy                   # Deploy all to Fly.io
  ./run.sh deploy-api              # Deploy REST API only
  ./run.sh deploy-websocket        # Deploy WebSocket only
  ./run.sh deploy-frontend         # Deploy Vue Frontend only

OPTIONS (passed through to bin scripts):
  --build      Build before starting
  --dev        Development mode
  --port PORT  Override port
  --logs       Show logs in foreground
  --no-creds   Skip credential prompting
  --dry-run    Show deployment summary without deploying
  --api        Test API only (for test command)
  --unit       Run unit tests (for test command)

SERVICES:
  - REST API:         Port 15000 (http://localhost:15000)
  - WebSocket:        Port 15100 (http://localhost:15100)
  - Vue Frontend:     Port 15173 (http://localhost:15173)

EXAMPLES:
  # Build all services
  ./run.sh build

  # Build and start all services
  ./run.sh start-all --build

  # Start REST API in dev mode
  ./run.sh start-api --dev

  # Stop all services
  ./run.sh stop

  # Check status
  ./run.sh status

  # Deploy all to Fly.io
  ./run.sh deploy

  # Run tests
  ./run.sh test
EOF
}

# ============================================================================
# INTERACTIVE MODE: Simple numbered menu
# ============================================================================

# Get service status string
_get_status_display() {
  local api_status websocket_status frontend_status

  if lsof -i :15000 -sTCP:LISTEN -t >/dev/null 2>&1; then
    api_status="${GREEN}Running${NC}"
  else
    api_status="${RED}Stopped${NC}"
  fi

  if lsof -i :15100 -sTCP:LISTEN -t >/dev/null 2>&1; then
    websocket_status="${GREEN}Running${NC}"
  else
    websocket_status="${RED}Stopped${NC}"
  fi

  if lsof -i :15173 -sTCP:LISTEN -t >/dev/null 2>&1; then
    frontend_status="${GREEN}Running${NC}"
  else
    frontend_status="${RED}Stopped${NC}"
  fi

  echo "REST API: $api_status | WebSocket: $websocket_status | Vue: $frontend_status"
}

# Main interactive menu - simple numbered selection
interactive_mode() {
  local options=(
    "Build All Services"
    "Start All Services"
    "Start REST API only"
    "Start WebSocket only"
    "Start Vue Frontend only"
    "Stop All Services"
    "Show Status"
    "Deploy All to Fly.io"
    "Run Tests"
    "Exit"
  )

  local opts_count=${#options[@]}

  # Print menu
  clear 2>/dev/null
  echo ""
  echo "========================================"
  echo "  DAWPerformOnCodes C# - Service Manager"
  echo "========================================"
  echo ""
  echo -e "Status: $(_get_status_display)"
  echo ""
  echo "CLI Mode: ./run.sh --help"
  echo ""
  echo "Select an action:"
  echo ""

  local idx=0
  for opt in "${options[@]}"; do
    local num=$((idx + 1))
    echo "  [$num] $opt"
    ((idx++))
  done

  echo ""
  echo -n "Your choice (1-$opts_count, or Q to quit): "

  # Read user input
  local choice
  read -r choice

  # Handle input
  # Check if choice is a valid number within range
  if [[ "$choice" =~ ^[0-9]+$ ]] && [ "$choice" -ge 1 ] && [ "$choice" -le "$opts_count" ]; then
    execute_selection $((choice - 1))
    exit $?
  fi

  case "$choice" in
    q|Q|exit|EXIT|"")
      echo "Exiting."
      exit 0
      ;;
    *)
      echo "Invalid choice: '$choice'"
      echo "Please enter a number between 1 and $opts_count, or Q to quit."
      exit 1
      ;;
  esac
}

# Execute selected menu item
execute_selection() {
  local selection=$1

  case $selection in
    0) # Build All Services
      build_all
      ;;
    1) # Start All Services
      echo -e "${BLUE}Starting all services...${NC}"
      echo ""
      "$BIN_DIR/start-all.sh"
      ;;
    2) # Start REST API only
      echo -e "${BLUE}Starting REST API...${NC}"
      echo ""
      "$BIN_DIR/start-rest-api.sh"
      ;;
    3) # Start WebSocket only
      echo -e "${BLUE}Starting WebSocket server...${NC}"
      echo ""
      "$BIN_DIR/start-websocket.sh"
      ;;
    4) # Start Vue Frontend only
      start_frontend
      ;;
    5) # Stop All Services
      stop_all
      ;;
    6) # Show Status
      show_status
      ;;
    7) # Deploy All to Fly.io
      deploy_all
      ;;
    8) # Run Tests
      echo -e "${BLUE}Running tests...${NC}"
      echo ""
      "$BIN_DIR/test.sh"
      ;;
    9) # Exit
      echo "Exiting."
      exit 0
      ;;
  esac

  echo ""
  echo -e "${GREEN}Done.${NC}"
}

# ============================================================================
# MAIN: Parse arguments and route to appropriate mode
# =============================================================================

main() {
  # No arguments or -i/--interactive = interactive mode
  if [ $# -eq 0 ] || [ "$1" = "-i" ] || [ "$1" = "--interactive" ]; then
    interactive_mode
  else
    # Has arguments = CLI mode
    if [ "$1" = "--help" ] || [ "$1" = "-h" ]; then
      show_help
    else
      cli_mode "$@"
    fi
  fi
}

main "$@"
