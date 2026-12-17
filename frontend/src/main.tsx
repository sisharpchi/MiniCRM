import { createRoot } from "react-dom/client";
import { setNonce } from "get-nonce";
import { useEffect, useState, useContext, type ReactNode } from "react";
import {
  BrowserRouter,
  Link,
  NavLink,
  Route,
  Routes,
  Navigate,
  useNavigate,
  useMatch,
} from "react-router-dom";
import {
  QueryClient,
  QueryClientProvider,
  QueryCache,
  MutationCache,
  useMutation,
  useQuery,
} from "@tanstack/react-query";
import { CalendarDays, Columns3, ContactRound, LogOut, Globe, Settings as Gear, SquareCheck } from "lucide-react";
import { Contacts, ContactDetail } from "./pages/contacts";
import {
  type Identity,
  type Workspace,
  request,
  write,
  directory,
  Problem,
  Scope,
} from "./lib/api";
import { useText, Locale, languages, type Language } from "./lib/i18n";
import { Button } from "./components/ui/button";
import { Loading, Failure } from "./components/ui/status";
import { Auth } from "./features/access/auth";
import { Picker } from "./features/access/picker";
import { Settings } from "./pages/settings";
import { Pipeline } from "./pages/pipeline";
import { DealDetail } from "./pages/deal-detail";
import { Tasks } from "./pages/tasks";
import { Today } from "./pages/today";
import "./style.css";

const styleNonce = document.querySelector<HTMLMetaElement>('meta[name="minicrm-style-nonce"]')?.nonce;
if (styleNonce && styleNonce !== "__MINICRM_STYLE_NONCE__") setNonce(styleNonce);

function createClient(onError?: (error: Error) => void) {
  return new QueryClient({
    queryCache: new QueryCache({ onError }),
    mutationCache: new MutationCache({ onError }),
    defaultOptions: {
      queries: { retry: false, gcTime: 0 },
      mutations: { retry: false, gcTime: 0 },
    },
  });
}

const channel = new BroadcastChannel("minicrm-session");
function renew(loggedOut = false) {
  channel.postMessage("refresh");
  if (loggedOut) window.location.replace("/");
  else window.location.reload();
}
function Header({
  teams,
  workspace,
  identity,
  children,
}: {
  teams?: Workspace[];
  workspace?: Workspace;
  identity?: Identity;
  children?: ReactNode;
}) {
  const navigate = useNavigate();
  const t = useText();
  const { lang, change } = useContext(Locale);
  const logout = useMutation({
    mutationFn: () => write("/api/auth/logout", "POST"),
    onSuccess: () => renew(true),
  });
  return (
    <>
      <header className="border-b bg-white">
        <div className="bar">
          <Link
            className="flex items-center gap-2 text-xl font-bold tracking-tight"
            to="/"
          >
            <svg width="32" height="30" viewBox="0 0 32 30" aria-hidden>
              <path
                d="M0 29V1L15 15v14l-8-8v8zM32 29V1L17 15v14l8-8v8z"
                fill="#086451"
              />
              <path d="M8 1h16l-8 7z" fill="#45c997" />
            </svg>
            MiniCRM
          </Link>
          {workspace && (
            <select
              className="order-last w-full md:order-none md:max-w-48"
              aria-label={t("Workspace")}
              value={workspace.id}
              onChange={(e) =>
                navigate(
                  e.target.value
                    ? "/w/" + encodeURIComponent(e.target.value) + "/settings"
                    : "/",
                )
              }
            >
              <option value="">{t("Create or join")}</option>
              {teams?.map((team) => (
                <option key={team.id} value={team.id}>
                  {team.name}
                </option>
              ))}
            </select>
          )}
          {children}
          <label className="ml-auto flex items-center gap-1">
            <Globe className="hidden size-4 sm:block" />
            <select
              aria-label={t("Language")}
              className="w-auto"
              value={lang}
              onChange={(e) => change(e.target.value as Language)}
            >
              {Object.entries(languages).map(([key, name]) => (
                <option key={key} value={key}>
                  {name}
                </option>
              ))}
            </select>
          </label>
          {identity && (
            <>
              <span
                className="avatar hidden lg:flex"
                title={identity.displayName}
              >
                {identity.displayName.slice(0, 1).toUpperCase()}
              </span>
              <Button
                variant="ghost"
                className="px-2"
                title={t("Sign out")}
                aria-label={t("Sign out")}
                disabled={logout.isPending}
                onClick={() => logout.mutate()}
              >
                <LogOut />
                <span className="hidden xl:inline">{t("Sign out")}</span>
              </Button>
            </>
          )}
        </div>
      </header>
      <Failure error={logout.error} />
    </>
  );
}

function WorkspaceRoutes({
  workspace,
  identity,
}: {
  workspace: Workspace;
  identity: Identity;
}) {
  const navigate = useNavigate();
  const [client] = useState(() => {
    const activePath = "/w/" + encodeURIComponent(workspace.id) + "/";
    return createClient((error) => {
      if (
        error instanceof Problem &&
        window.location.pathname.startsWith(activePath)
      ) {
        if (error.status === 401) window.location.reload();
        if (error.status === 403 && error.code === "access_denied")
          navigate("/denied", { replace: true });
      }
    });
  });
  useEffect(() => () => client.clear(), [client]);
  return (
    <Scope.Provider value={{ workspace, identity }}>
      <QueryClientProvider client={client}>
        <Routes>
          <Route path="/w/:id/today" element={<Today />} />
          <Route path="/w/:id/pipeline" element={<Pipeline />} />
          <Route path="/w/:id/deals/:dealId" element={<DealDetail />} />
          <Route path="/w/:id/tasks" element={<Tasks />} />
          <Route path="/w/:id/contacts" element={<Contacts />} />
          <Route
            path="/w/:id/contacts/:contactId"
            element={<ContactDetail />}
          />
          <Route path="/w/:id/settings" element={<Settings />} />
          <Route
            path="*"
            element={
              <Navigate replace to={"/w/" + workspace.id + "/settings"} />
            }
          />
        </Routes>
      </QueryClientProvider>
    </Scope.Provider>
  );
}

function Account({ identity }: { identity: Identity }) {
  const t = useText();
  const match = useMatch("/w/:id/*");
  const denied = !!useMatch("/denied");
  const teams = useQuery({
    queryKey: ["workspaces", identity.userId],
    queryFn: ({ signal }) => directory<Workspace>("/api/workspaces", signal),
    refetchInterval: 60000,
  });
  const workspace = teams.data?.find((team) => team.id === match?.params.id);
  return (
    <>
      <Header teams={teams.data} workspace={workspace} identity={identity}>
        {workspace && (
          <nav className="order-last flex w-full flex-wrap gap-1 md:order-none md:w-auto">
            <NavLink to={"/w/" + workspace.id + "/today"}>
              <CalendarDays size={16} />
              {t("Today")}
            </NavLink>
            <NavLink to={"/w/" + workspace.id + "/pipeline"}>
              <Columns3 size={16} />
              {t("Pipeline")}
            </NavLink>
            <NavLink to={"/w/" + workspace.id + "/contacts"}>
              <ContactRound size={16} />
              {t("Contacts")}
            </NavLink>
            <NavLink to={"/w/" + workspace.id + "/tasks"}>
              <SquareCheck size={16} />
              {t("Tasks")}
            </NavLink>
            <NavLink to={"/w/" + workspace.id + "/settings"}>
              <Gear size={16} />
              {t("Settings")}
            </NavLink>
          </nav>
        )}
      </Header>
      {teams.isPending ? (
        <main>
          <Loading />
        </main>
      ) : teams.error ? (
        <main>
          <Failure error={teams.error} retry={teams.refetch} />
        </main>
      ) : workspace ? (
        <WorkspaceRoutes
          key={workspace.id}
          workspace={workspace}
          identity={identity}
        />
      ) : (
        <Picker
          teams={teams.data}
          refresh={teams.refetch}
          denied={denied || !!match}
        />
      )}
    </>
  );
}

function App() {
  const [lang, setLang] = useState<Language>(() => {
    const value = localStorage.getItem("locale");
    return value === "ru" || value === "uz" ? value : "en";
  });
  useEffect(() => {
    document.documentElement.lang = lang;
    localStorage.setItem("locale", lang);
  }, [lang]);
  useEffect(() => {
    channel.onmessage = () => window.location.reload();
    const restore = (event: PageTransitionEvent) => {
      if (event.persisted) window.location.reload();
    };
    window.addEventListener("pageshow", restore);
    return () => window.removeEventListener("pageshow", restore);
  }, []);
  const direct = useMatch("/w/:id/*");
  const me = useQuery({
    queryKey: ["me"],
    queryFn: ({ signal }) => request<Identity>("/api/auth/me", { signal }),
  });
  return (
    <Locale.Provider value={{ lang, change: setLang }}>
      {me.isPending ? (
        <main>
          <Loading />
        </main>
      ) : me.error ? (
        <>
          <Header />
          {me.error instanceof Problem && me.error.status === 401 ? (
            <Auth expired={!!direct} refresh={renew} />
          ) : (
            <main>
              <Failure error={me.error} retry={me.refetch} />
            </main>
          )}
        </>
      ) : (
        <Account key={me.data.userId} identity={me.data} />
      )}
    </Locale.Provider>
  );
}

const accountClient = createClient((error) => {
  if (
    error instanceof Problem &&
    error.status === 401 &&
    accountClient.getQueryData(["me"])
  )
    window.location.reload();
});
createRoot(document.getElementById("root")!).render(
  <BrowserRouter>
    <QueryClientProvider client={accountClient}>
      <App />
    </QueryClientProvider>
  </BrowserRouter>,
);
