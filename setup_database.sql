-- 1. 프로필 테이블 생성
create table if not exists public.profiles (
  id uuid primary key,                     -- Supabase Auth의 User ID
  login_id text not null,                  -- 로그인 아이디
  name text,                               -- 이름
  phone text,                              -- 전화번호
  dog_name text,                           -- 강아지 이름
  role text default '일반사용자' not null, -- '일반사용자', '어드민대기', '관리자'
  created_at timestamp with time zone default timezone('utc'::text, now()) not null
);

alter table public.profiles disable row level security;

-- 2. 시뮬레이션 테이블 생성
create table if not exists public.simulation_triggers (
  id bigint primary key generated always as identity,
  force_hot_event boolean default false not null,
  force_cold_event boolean default false not null,
  force_hungry_event boolean default false not null,
  force_pressure_event boolean default false not null,
  updated_at timestamp with time zone default timezone('utc'::text, now()) not null
);

insert into public.simulation_triggers (id, force_hot_event, force_cold_event, force_hungry_event, force_pressure_event)
values (1, false, false, false, false)
on conflict (id) do nothing;

alter table public.simulation_triggers disable row level security;

-- 3. 이벤트 로그 테이블 생성
create table if not exists public.event_logs (
  id bigint primary key generated always as identity,
  event_name text not null,
  status_from text,
  status_to text,
  captured_sensors jsonb,
  created_at timestamp with time zone default timezone('utc'::text, now()) not null
);

alter table public.event_logs disable row level security;

-- 4. 임시 어드민(admin / admin123) 프로필 강제 인서트
-- (Auth 회원가입은 이미 완료되어 UUID '37aa7e53-2bd0-4fdd-8912-50e128185871'가 발급되었습니다)
insert into public.profiles (id, login_id, name, phone, dog_name, role)
values ('37aa7e53-2bd0-4fdd-8912-50e128185871', 'admin', '어드민', '010-0000-0000', '관리견', '관리자')
on conflict (id) do update set role = '관리자';
