import React, { createContext, useContext, useEffect, useMemo, useState } from 'react';

interface RouterContextValue {
  pathname: string;
  search: string;
  params: Record<string, string>;
  navigate: (to: string, options?: { replace?: boolean }) => void;
}

const RouterContext = createContext<RouterContextValue>({
  pathname: '/',
  search: '',
  params: {},
  navigate: () => {},
});

const ParamsContext = createContext<Record<string, string>>({});

export function BrowserRouter({ children }: { children: React.ReactNode }) {
  const [loc, setLoc] = useState(() => ({
    pathname: window.location.pathname || '/',
    search: window.location.search || '',
  }));

  useEffect(() => {
    const onPopState = () => {
      setLoc({
        pathname: window.location.pathname || '/',
        search: window.location.search || '',
      });
    };
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, []);

  const navigate = (to: string, options?: { replace?: boolean }) => {
    const url = new URL(to, window.location.origin);
    if (options?.replace) {
      window.history.replaceState({}, '', url.pathname + url.search);
    } else {
      window.history.pushState({}, '', url.pathname + url.search);
    }
    setLoc({ pathname: url.pathname, search: url.search });
    window.scrollTo({ top: 0 });
  };

  const value = useMemo(
    () => ({ pathname: loc.pathname, search: loc.search, params: {}, navigate }),
    [loc.pathname, loc.search]
  );

  return <RouterContext.Provider value={value}>{children}</RouterContext.Provider>;
}

function matchPath(pattern: string, pathname: string): Record<string, string> | null {
  if (pattern === '*') return {};
  const pSegs = pattern.split('/').filter(Boolean);
  const aSegs = pathname.split('/').filter(Boolean);
  if (pSegs.length !== aSegs.length) return null;

  const params: Record<string, string> = {};
  for (let i = 0; i < pSegs.length; i++) {
    const p = pSegs[i];
    const a = aSegs[i];
    if (p.startsWith(':')) {
      params[p.slice(1)] = decodeURIComponent(a);
    } else if (p !== a) {
      return null;
    }
  }
  return params;
}

export interface RouteProps {
  path: string;
  element: React.ReactNode;
}

export function Route(_props: RouteProps) {
  return null;
}

export function Routes({ children }: { children: React.ReactNode }) {
  const { pathname } = useContext(RouterContext);
  const childArray = React.Children.toArray(children) as React.ReactElement<RouteProps>[];

  for (const child of childArray) {
    if (!React.isValidElement(child)) continue;
    const matched = matchPath(child.props.path, pathname);
    if (matched !== null) {
      return <ParamsContext.Provider value={matched}>{child.props.element}</ParamsContext.Provider>;
    }
  }

  return null;
}

export function Link({
  to,
  className,
  children,
  onClick,
}: {
  to: string;
  className?: string;
  children: React.ReactNode;
  onClick?: () => void;
}) {
  const { navigate } = useContext(RouterContext);
  return (
    <a
      href={to}
      className={className}
      onClick={(e) => {
        if (e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        e.preventDefault();
        onClick?.();
        navigate(to);
      }}
    >
      {children}
    </a>
  );
}

export function NavLink({
  to,
  className,
  children,
  onClick,
}: {
  to: string;
  className: string | ((props: { isActive: boolean }) => string);
  children: React.ReactNode;
  onClick?: () => void;
}) {
  const { pathname, navigate } = useContext(RouterContext);
  const isActive = to === '/' ? pathname === '/' : pathname === to || pathname.startsWith(`${to}/`);
  const resolvedClass = typeof className === 'function' ? className({ isActive }) : className;

  return (
    <a
      href={to}
      className={resolvedClass}
      onClick={(e) => {
        if (e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        e.preventDefault();
        onClick?.();
        navigate(to);
      }}
    >
      {children}
    </a>
  );
}

export function Navigate({ to, replace }: { to: string; replace?: boolean }) {
  const { navigate } = useContext(RouterContext);
  useEffect(() => {
    navigate(to, { replace });
  }, [to, replace]);
  return null;
}

export function useNavigate() {
  return useContext(RouterContext).navigate;
}

export function useLocation() {
  const { pathname, search } = useContext(RouterContext);
  return { pathname, search };
}

export function useParams<T extends Record<string, string | undefined>>(): T {
  return useContext(ParamsContext) as T;
}
